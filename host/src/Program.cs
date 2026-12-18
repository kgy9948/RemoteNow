using System.Diagnostics;
using System.Reflection;
using System.ServiceProcess;

namespace RemoteNow;

/// <summary>
/// 실행 방식
///  (인자 없음 · --tray)  사용자 창. 서비스 모드가 켜져 있으면 서버는 서비스의 에이전트가 맡고, 창은 파이프로 그 상태를 본다.
///  --agent              SYSTEM 에이전트 (서비스가 사용자 세션에 띄움): 서버 · 캡처 · 입력. 창 없음.
///  --service            Windows 서비스 본체: 에이전트를 지금 콘솔 세션에 띄우고 지켜본다.
///  --install-service / --uninstall-service   (관리자) 서비스 등록 · 해제
///  --boot               작업 스케줄러 '부팅 시' 작업 본체 (SYSTEM): 서비스와 같은 감시 루프
///  --install-boottask / --uninstall-boottask (관리자) 부팅 작업 등록 · 해제
///  --connect 주소        다른 PC 에 바로 연결 (Windows 클라이언트)
/// </summary>
public static class Program
{
    public static string Version => (Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0.0").Split('+')[0];
    public const string ServiceName = "RemoteNow";
    /// <summary>normal · admin · system</summary>
    public static string Mode => Native.IsSystem ? "system" : Native.IsAdmin ? "admin" : "normal";
    public static string OwnerProfile;
    /// <summary>개발 시험용: 127.0.0.1 에서만 듣고 LAN 검색 · 방화벽 규칙 없음 (--loopback). --test-pin 은 이것과 같이 쓸 때만</summary>
    public static bool Loopback;
    public static string TestPin;
    /// <summary>개발 시험용 (--loopback 과 같이): 입력을 넣지 않고 dry-input.log 에 적기만 한다</summary>
    public static bool DryInput;

    public static string DownloadDir(Config c)
    {
        if (!string.IsNullOrEmpty(c.DownloadDir)) return c.DownloadDir;
        var prof = Native.IsSystem ? OwnerProfile : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(prof ?? Path.GetTempPath(), "Downloads", "RemoteNow");
    }

    public static string ServiceDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RemoteNow");

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Contains("--service")) { Config.Dir = ServiceDir; ServiceBase.Run(new AgentService()); return 0; }
            if (args.Contains("--agent")) { Config.Dir = ServiceDir; return Agent.Run(); }
            if (args.Contains("--boot"))
            {
                Config.Dir = ServiceDir;
                using var bm = new Mutex(true, "Global\\RemoteNow.Boot", out bool bfirst);
                if (!bfirst) return 0;
                Log.Write("부팅 작업 시작 (SYSTEM=" + Native.IsSystem + ")");
                new AgentService().RunBlocking();
                return 0;
            }
            if (args.Contains("--install-boottask")) return ServiceSetup.Install(args, true) ? 0 : 1;
            if (args.Contains("--uninstall-boottask")) return ServiceSetup.Uninstall() ? 0 : 1;
            if (args.Contains("--install-service")) return ServiceSetup.Install(args) ? 0 : 1;
            if (args.Contains("--uninstall-service")) return ServiceSetup.Uninstall() ? 0 : 1;
            if (args.Contains("--create-task")) return Native.IsAdmin && Startup.CreateTask() ? 0 : 1;
            if (args.Contains("--delete-task")) { if (Native.IsAdmin) Startup.DeleteTask(); return 0; }
        }
        catch (Exception ex) { Log.Write("시작 오류: " + ex); return 1; }

        Loopback = args.Contains("--loopback");
        int cd = Array.IndexOf(args, "--cfgdir");
        if (cd >= 0 && cd + 1 < args.Length) Config.Dir = args[cd + 1];
        int tp = Array.IndexOf(args, "--test-pin");
        if (Loopback && tp >= 0 && tp + 1 < args.Length) TestPin = args[tp + 1];
        DryInput = Loopback && args.Contains("--dry-input");

        // 개발 시험용: --loopback --headless → 창 · 트레이 없이 서버만 (설치된 RemoteNow 와 부딪히지 않게 UI 뮤텍스도 쓰지 않음)
        if (Loopback && args.Contains("--headless"))
        {
            var hc = new Core(Config.Load()); hc.Start();
            Log.Write("headless 시험 서버");
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }

        int wait = Array.IndexOf(args, "--wait-pid");
        if (wait >= 0 && wait + 1 < args.Length && int.TryParse(args[wait + 1], out int pid))
            try { Process.GetProcessById(pid).WaitForExit(15000); } catch { }

        ApplicationConfiguration.Initialize();
        int shot = Array.IndexOf(args, "--shot");
        if (shot >= 0 && shot + 1 < args.Length) return Shot.Run(args[shot + 1], shot + 2 < args.Length ? args[shot + 2] : "ko");
        string connect = null;
        int ci = Array.IndexOf(args, "--connect");
        if (ci >= 0 && ci + 1 < args.Length) connect = args[ci + 1];

        var cfg0 = Config.Load();
        // 관리자 방식인데 일반 권한으로 켜졌으면 (직접 실행 · 업데이트 뒤) 관리자 작업으로 넘긴다 (작업이 이 exe 를 가리킬 때만)
        if (cfg0.RunMode == "admin" && !Native.IsAdmin && !args.Contains("--no-elevate") && !ServiceSetup.Running
            && Startup.TaskExists && Startup.TaskPointsHere())
        {
            if (!args.Contains("--tray")) ShowOnce.Mark();
            if (Startup.RunTask()) return 0;
        }

        var mutex = new Mutex(true, "Local\\RemoteNow.UI", out bool first);
        if (!first)
        {
            bool got = false;
            if (args.Contains("--tray") || args.Contains("--wait-pid"))   // 넘겨 준 쪽이 아직 끝나는 중일 수 있음
                try { got = mutex.WaitOne(5000); } catch (AbandonedMutexException) { got = true; }
            if (!got)
            {
                try { using var ev = EventWaitHandle.OpenExisting("Local\\RemoteNow.Show"); ev.Set(); } catch { }
                return 0;
            }
        }
        I18n.Init(cfg0.Language);
        bool hidden = args.Contains("--tray") && !ShowOnce.Take();
        ICore core;
        // 부팅 작업 방식이면 에이전트(로그인 전부터 실행 중)가 파이프를 열 때까지 잠깐 기다린다
        if (cfg0.RunMode == "boottask" && !BootTask.AgentUp) for (int i = 0; i < 50 && !BootTask.AgentUp; i++) Thread.Sleep(200);
        if (ServiceSetup.Running || BootTask.AgentUp) core = new PipeCore();
        else
        {
            var local = new Core(Config.Load());
            local.Start();
            core = local;
        }
        var win = new MainWindow(core, startHidden: hidden);
        if (connect != null) win.Shown += (s, e) => win.Connect(connect);
        Application.Run(win);
        (core as Core)?.Stop();
        GC.KeepAlive(mutex);
        return 0;
    }
}

/// <summary>서버 쪽 전부 (설정 · 페어링 · 스트림 · HTTPS · 검색). 일반 · 관리자 모드는 창 프로세스 안에서, 서비스 모드는 에이전트 안에서 돈다</summary>
public sealed class Core : ICore
{
    public readonly Config Cfg; public readonly Auth Auth; public readonly Streamer Stream; public readonly Server Server;
    public Core(Config cfg)
    {
        Cfg = cfg; Auth = new Auth(cfg); Stream = new Streamer(cfg); Server = new Server(cfg, Auth, Stream);
        Auth.Changed += () => Changed?.Invoke();
        Server.SessionsChanged += () => Changed?.Invoke();
    }
    public event Action Changed;

    public void Start()
    {
        try { Server.StartAsync().GetAwaiter().GetResult(); }
        catch (Exception ex) { Log.Write($"서버를 열지 못함 (포트 {Cfg.Port}): {ex.Message}"); ServerError = ex.Message; }
        if (!Program.Loopback)
        {
            Discovery.Start(Cfg, () => Server.Fingerprint);
            if (Native.IsAdmin) Firewall.Ensure(Cfg.Port);
        }
        Task.Run(() => Stream.Available);   // 인코더 미리 확인
    }
    public void Stop() { Discovery.Stop(); Server.Kick(); Server.StopAsync().Wait(3000); }
    public string ServerError;

    public Status GetStatus() => new()
    {
        Name = Cfg.HostName, Port = Cfg.Port, Pin = Auth.CurrentPin, PinExpires = Auth.PinExpires, Fingerprint = Server.Fingerprint,
        Mode = Program.Mode, Error = ServerError, Ffmpeg = Stream.Ffmpeg, Encoder = Stream.Ffmpeg == null ? "" : Stream.Encoder,
        Addresses = NetAddrs.All().Select(a => new Status.Addr { Ip = a.ip, Kind = a.kind, Name = a.name }).ToList(),
        Devices = Cfg.Devices.Select(d => new Status.Dev { Id = d.Id, Name = d.Name, LastSeen = d.LastSeen }).ToList(),
        Sessions = Server.Sessions.Values.Where(s => s.Kind == "input").Select(s => new Status.Sess { Id = s.Id, Device = s.Device, Ip = s.Ip, Since = s.Since }).ToList(),
        Version = Program.Version, Labs = new(Cfg.Labs ?? new())
    };
    public void NewPin() => Auth.NewPin();
    public void Forget(string id) => Auth.Forget(id);
    public void Kick(string id) => Server.Kick(id);
    public void SetName(string name) { if (!string.IsNullOrWhiteSpace(name)) { Cfg.HostName = name.Trim(); Cfg.Save(); Changed?.Invoke(); } }
    public void SetQuality(int maxW, int fps, int kbps) { Cfg.MaxWidth = maxW; Cfg.Fps = fps; Cfg.Kbps = kbps; Cfg.Save(); }
    public static readonly string[] LabKeys = { "lab.lockOnDisconnect", "lab.idleFrames" };
    public void SetLab(string key, bool on)
    {
        if (!LabKeys.Contains(key)) return;
        Cfg.Labs = new Dictionary<string, bool>(Cfg.Labs ?? new()) { [key] = on };
        Cfg.Save();
        Log.Write($"실험실 {key} = {(on ? "켬" : "끔")}");
        Changed?.Invoke();
    }
}

/// <summary>방화벽 규칙 (관리자일 때만 만들 수 있음): 이 exe 의 TCP 포트 · UDP 검색 포트</summary>
public static class Firewall
{
    public static void Ensure(int port)
    {
        try
        {
            var exe = Environment.ProcessPath;
            Run($"advfirewall firewall delete rule name=\"RemoteNow\"");
            Run($"advfirewall firewall add rule name=\"RemoteNow\" dir=in action=allow program=\"{exe}\" protocol=TCP localport={port} profile=private,domain");
            Run($"advfirewall firewall add rule name=\"RemoteNow\" dir=in action=allow program=\"{exe}\" protocol=UDP localport={Discovery.Port} profile=private,domain");
        }
        catch (Exception ex) { Log.Write("방화벽 규칙 실패: " + ex.Message); }
    }
    public static void Remove() { try { Run("advfirewall firewall delete rule name=\"RemoteNow\""); } catch { } }
    static void Run(string a)
    {
        using var p = Process.Start(new ProcessStartInfo("netsh.exe", a) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
        p.StandardOutput.ReadToEnd(); p.WaitForExit(10000);
    }
}
