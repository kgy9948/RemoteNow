// 명령줄: RemoteNow.exe status [--json]  켜져 있는 RemoteNow 의 상태만 알려 줌 (창 없음)
//   PIN · 주소 · 기기 이름은 알려 주지 않고, 원격으로 무엇을 하게 하는 명령도 없음
// 포트 알림: 다른 앱이 이 PC 의 포트가 무엇인지 알 수 있게 (NowKit/PORTS.md)
using NamuLabs;
using NowKit;

namespace RemoteNow;

static class Commands
{
    public static int Handle(string[] args)
    {
        if (!CmdPipe.IsCommand(args, "status")) return -1;
        I18n.Init(Config.Load().Language);
        // 창은 꺼져 있고 로그인 전부터 도는 에이전트만 켜져 있을 때
        if (args.Skip(1).All(a => a == "--json") && CmdPipe.Ask("FarHand", new[] { "status" }, 3000, out _, out bool late) == null && !late && (ServiceSetup.Running || BootTask.AgentUp))
        {
            var core = new PipeCore(); Status s = null;
            for (int i = 0; i < 30 && (s = core.GetStatus()).Version == null && s.Error == null; i++) Thread.Sleep(100);
            if (s?.Version != null) { var d = Of(s); CmdPipe.Print(args.Contains("--json") ? CmdPipe.Json(d) : string.Join("\n", d.Where(x => x.Key != "ok").Select(x => x.Key.PadRight(10) + " " + (x.Value is string v ? v : CmdPipe.Json(x.Value))))); return 0; }
        }
        return CmdPipe.Run("FarHand", args, Program.Version, !I18n.English);
    }

    static Dictionary<string, object> Of(Status s) => CmdPipe.Ok("version", s.Version, "running", true, "viewers", s.Sessions?.Count ?? 0,
        "mode", s.Mode == "system" ? "service" : s.Mode == "admin" ? "admin" : "user", "listening", string.IsNullOrEmpty(s.Error), "port", s.Port);

    public static void Serve(ICore core) => CmdPipe.Serve("FarHand", a => a.Length == 1 && a[0] == "status" ? Of(core.GetStatus()) : null, Log.Write);

    /// <summary>연 포트를 알림. SYSTEM 으로 돌 때는 쓰지 않음 (누구나 만들 수 있는 폴더에 SYSTEM 권한으로 쓰지 않게)</summary>
    public static void WritePorts(Config c)
    {
        if (Native.IsSystem) return;
        if (Program.Loopback) PortFile.UseFolder(Path.Combine(Config.Dir, "ports"));   // 시험용
        var a = new PortApp { Id = "farhand", Name = "FarHand", Version = Program.Version,
            Ports = { new PortInfo { Port = c.Port, Purpose = "원격 연결", PurposeEn = "Remote connections", WebPath = "/", WebTitle = "FarHand", Https = true, Scope = Program.Loopback ? "pc" : "lan" } } };
        if (!Program.Loopback) a.Ports.Add(new PortInfo { Port = Discovery.Port, Proto = "udp", Purpose = "주변 기기 찾기", PurposeEn = "Find nearby devices" });
        PortFile.Write(a);
    }
    public static void RemovePorts() { if (!Native.IsSystem) PortFile.Remove("farhand"); }
}
