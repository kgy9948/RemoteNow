// 개발 시험용 (--loopback 으로 켰을 때만): 서비스 · 작업 스케줄러 · 자동 실행 · 관리자 확인 창을 흉내 낸다.
// 창을 시험하면서 이 PC 에 아무것도 등록하지 않고, 설치되어 돌고 있는 FarHand 와 이름(뮤텍스 · 이벤트 · 파이프)이 겹치지 않게.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RemoteNow;

static class FakeWindows
{
    public sealed class State { public bool Service { get; set; } public bool Task { get; set; } public bool Logon { get; set; } public bool Run { get; set; } public bool Deny { get; set; } public int Agent { get; set; } public List<string> Did { get; set; } = new(); }
    public static bool On => Program.Loopback;
    /// <summary>시험 하나의 폴더 (창의 설정 폴더). 가짜 서비스 쪽은 그 안의 svc</summary>
    public static string Root;
    static string F => Path.Combine(Root, "fake-windows.json");
    public static string Own(string name) => !On ? name : name + ".test." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((Root ?? "").ToLowerInvariant())))[..12];
    public static State S { get { try { return JsonSerializer.Deserialize<State>(File.ReadAllText(F)) ?? new(); } catch { return new(); } } }
    public static T Set<T>(Func<State, T> f) { var s = S; var r = f(s); File.WriteAllText(F, JsonSerializer.Serialize(s)); return r; }
    public static bool AgentAlive { get { int p = S.Agent; if (p == 0) return false; try { using var x = Process.GetProcessById(p); return !x.HasExited; } catch { return false; } } }

    static string Args(string dir) => $"--loopback --root \"{Root}\" --cfgdir \"{dir}\" --no-elevate" + (Program.DryInput ? " --dry-input" : "") + (Program.TestPin != null ? " --test-pin " + Program.TestPin : "") + (Program.TestScreen != null ? $" --test-screen \"{Program.TestScreen}\"" : "");
    /// <summary>창을 다시 켤 때도 시험용 옵션을 그대로</summary>
    public static string Again => On ? " " + Args(Config.Dir) : "";
    public static bool RunLogon() { Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--tray" + Again) { UseShellExecute = false }); return true; }

    /// <summary>관리자 확인을 받고 등록 · 해제한 셈 친다. 설정을 주고받는 것과 새 에이전트가 켜지는 것은 진짜와 같은 코드</summary>
    public static bool Elevated(string arg)
    {
        Log.Write("시험: 관리자 " + arg);
        if (Set(s => { s.Did.Add(arg); return s.Deny; })) return false;
        string svc = Path.Combine(Root, "svc");
        void Stop() { int p = S.Agent; Set(s => s.Agent = 0); if (p != 0) try { using var x = Process.GetProcessById(p); x.Kill(); x.WaitForExit(5000); } catch { } }
        switch (arg)
        {
            case "--install-service": case "--install-boottask":
                Stop(); Directory.CreateDirectory(svc); bool task = arg.EndsWith("task");
                var user = Config.Load(); var c = ServiceSetup.Handover(user, Config.Dir, svc, S.Service || S.Task, task, ""); user.RunMode = c.RunMode; user.InstallPath = c.InstallPath; user.Save();
                using (var a = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--headless --pipe " + Args(svc)) { UseShellExecute = false, CreateNoWindow = true })) Set(s => { s.Service = !task; s.Task = task; return s.Agent = a.Id; });
                return true;
            case "--uninstall-service": Stop(); Set(s => s.Service = s.Task = false); ServiceSetup.TakeBack(svc, Config.Dir); return true;
            case "--create-task": Set(s => s.Logon = true); return true;
            case "--delete-task": Set(s => s.Logon = false); return true;
        }
        return false;
    }
}
