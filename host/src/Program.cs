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
    /// <summary>개발 시험용 (--loopback 과 같이): 이 PC 의 화면 대신 보낼 영상 파일 ({mon} = 모니터 번호). 모니터 둘 · 클립보드도 가짜로 바뀐다</summary>
    public static string TestScreen;

    public static string DownloadDir(Config c)
    {
        if (!string.IsNullOrEmpty(c.DownloadDir)) return c.DownloadDir;
        var prof = Native.IsSystem ? OwnerProfile : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string dl = Path.Combine(prof ?? Path.GetTempPath(), "Downloads"), old = Path.Combine(dl, "RemoteNow");
        return Directory.Exists(old) && !Directory.Exists(Path.Combine(dl, "FarHand")) ? old : Path.Combine(dl, "FarHand");   // 쓰던 폴더가 있으면 그대로
    }

    public static string ServiceDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RemoteNow");

    /// <summary>이름이 바뀐 뒤: 로그온 작업을 새 exe 로 고쳐 쓰고 (관리자일 때), 아무도 옛 exe 를 부르지 않게 되면 지움. 서비스 · 부팅 작업은 등록한 앱 exe 가 없어지면 스스로 해제되므로, 새 버전으로 다시 등록할 때까지 옛 exe 를 남겨 둔다</summary>
    static void TakeOverOld(Config cfg)
    {
        try
        {
            if (Native.IsAdmin && Startup.TaskExists && Startup.TaskPointsHere(out bool old) && old) { Startup.CreateTask(); Log.Write("로그온 작업을 새 이름의 exe 로 고침"); }
            NowKit.TakeOver.Port(NowKit.PortFile.Folder, "remotenow");
            NowKit.Renamed.Settle("FarHand", new[] { "RemoteNow" }, Config.IsPortable ? new (string, string)[0] : new[] { (Config.OldDir, Config.NewDir) },
                () => Startup.TaskExists && Startup.TaskPointsHere(out bool o) && o
                    || BootParts.NeedsOldExe(Config.Load(), Environment.ProcessPath, ServiceSetup.Installed || BootTask.Exists || BootTask.AgentUp),
                Log.Write, busy: false);   // 같은 뮤텍스를 쥐고 있으므로 옛 이름의 창은 떠 있지 않음 (RemoteNow 라는 이름으로 도는 것은 서비스 쪽)
        }
        catch (Exception ex) { Log.Write("옛 이름 정리: " + ex.Message); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        // 옛 이름(RemoteNow.exe)으로 켜졌고 옆에 새 exe 가 있으면 그것으로 (옛 포터블판의 업데이트 · 이름이 바뀌기 전에 등록한 로그온 작업). 서비스 쪽 bin 폴더에는 새 이름의 exe 가 없어 그대로 돈다
        if (NowKit.Renamed.Handover(args, "FarHand", new[] { "RemoteNow" }, out int done0, args.Length > 0 && (!args[0].StartsWith('-') || args.Any(a => a.StartsWith("--install") || a.StartsWith("--uninstall") || a == "--revert-labs" || a.EndsWith("-task"))))) return done0;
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
            // 앱 제거(설치 프로그램의 cleanup.exec) · 문제가 생겼을 때: 실험실이 바꿔 둔 시스템 값을 원래대로
            if (args.Contains("--upnp-check")) { var r = Upnp.Check().GetAwaiter().GetResult(); Log.Write("UPnP 확인: " + r); try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "remotenow-upnp.txt"), r); } catch { } return 0; }
            if (args.Contains("--revert-labs"))
            {
                // 앱을 지울 때: 공유기에 열어 둔 포트도 닫음
                try { var uc = Config.Load(); if (uc.Upnp) Upnp.Unmap(uc.UpnpPort > 0 ? uc.UpnpPort : uc.Port).Wait(8000); } catch { }
                LabTweaks.RevertDir(Config.Dir);
                if (Native.IsAdmin) LabTweaks.RevertDir(ServiceDir);
                return 0;
            }
            if (args.Contains("--create-task")) return Native.IsAdmin && Startup.CreateTask() ? 0 : 1;
            if (args.Contains("--delete-task")) { if (Native.IsAdmin) Startup.DeleteTask(); return 0; }
        }
        catch (Exception ex) { Log.Write("시작 오류: " + ex); return 1; }

        Loopback = args.Contains("--loopback");
        int cd = Array.IndexOf(args, "--cfgdir");
        if (cd >= 0 && cd + 1 < args.Length) Config.Dir = args[cd + 1];
        int rt = Array.IndexOf(args, "--root"); FakeWindows.Root = rt >= 0 && rt + 1 < args.Length ? args[rt + 1] : Loopback ? Config.Dir : null;
        int tp = Array.IndexOf(args, "--test-pin");
        if (Loopback && tp >= 0 && tp + 1 < args.Length) TestPin = args[tp + 1];
        DryInput = Loopback && args.Contains("--dry-input");
        int ts = Array.IndexOf(args, "--test-screen");
        if (Loopback && ts >= 0 && ts + 1 < args.Length) TestScreen = args[ts + 1];

        if (Commands.Handle(args) is >= 0 and int code) return code;   // 명령줄 (status)

        // 개발 시험용: --loopback --headless → 창 · 트레이 없이 서버만 (설치된 RemoteNow 와 부딪히지 않게 UI 뮤텍스도 쓰지 않음)
        if (Loopback && args.Contains("--headless"))
        {
            var hc = new Core(Config.Load()); hc.Start(); Commands.Serve(hc);
            Log.Write("headless 시험 서버");
            if (args.Contains("--pipe")) new Thread(() => { hc.Cfg.OwnerSid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; PipeHost.Run(hc, default); }) { IsBackground = true }.Start();
            // 시험: 표준 입력의 한 줄 = 창이 서비스에게 보내는 것과 같은 명령
            if (args.Contains("--stdin")) for (string l; (l = Console.In.ReadLine()) != null;) try { PipeHost.Do(hc, System.Text.Json.Nodes.JsonNode.Parse(l)); } catch (Exception ex) { Log.Write("시험 명령: " + ex.Message); }
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }

        int wait = Array.IndexOf(args, "--wait-pid");
        if (wait >= 0 && wait + 1 < args.Length && int.TryParse(args[wait + 1], out int pid))
            try { Process.GetProcessById(pid).WaitForExit(15000); } catch { }

        ApplicationConfiguration.Initialize();
        // 단추 하나의 오류로 '처리되지 않은 예외' 창이 뜨거나 원격 접속까지 꺼지지 않게: 적어 두고 계속
        Application.ThreadException += (s, e) => Log.Write("창 오류: " + e.Exception);
        TaskScheduler.UnobservedTaskException += (s, e) => e.SetObserved();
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
            // 이미 관리자 권한으로 켜져 있으면 그 창을 보여 줌 (작업은 하나만 도므로 다시 실행해도 아무 일이 없다)
            if (!args.Contains("--tray") && !args.Contains("--wait-pid") && ShowSignal.Send()) return 0;
            if (!args.Contains("--tray")) ShowOnce.Mark();
            if (Startup.RunTask()) return 0;
        }

        // 관리자 권한으로 켜진 창의 뮤텍스는 일반 권한에서 열 수 없음 → 이미 켜져 있는 것
        Mutex mutex = null; bool first = false;
        for (int i = 0; i < 25; i++)
            try { mutex = new Mutex(true, FakeWindows.Own("Local\\RemoteNow.UI"), out first); break; }
            catch (UnauthorizedAccessException) { if (!args.Contains("--wait-pid")) break; Thread.Sleep(200); }
        if (mutex == null) { ShowSignal.Send(); return 0; }
        if (!first)
        {
            bool got = false;
            if (args.Contains("--tray") || args.Contains("--wait-pid"))   // 넘겨 준 쪽이 아직 끝나는 중일 수 있음
                try { got = mutex.WaitOne(5000); } catch (AbandonedMutexException) { got = true; }
            if (!got)
            {
                ShowSignal.Send();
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
        Commands.Serve(core);
        if (!Loopback) TakeOverOld(cfg0);
        var win = new MainWindow(core, startHidden: hidden);
        win.WatchBoot(cfg0, core is PipeCore);
        int pg = Array.IndexOf(args, "--page");
        if (pg >= 0 && pg + 1 < args.Length && args[pg + 1] is "home" or "settings") win.Shown += (s, e) => win.ShowPage(args[pg + 1]);
        if (connect != null) win.Shown += (s, e) => win.Connect(connect);
        Application.Run(win);
        NamuLabs.CmdPipe.Stop();
        (core as Core)?.Stop();
        GC.KeepAlive(mutex);
        return 0;
    }
}

/// <summary>두 번째로 켰을 때 먼저 켜진 창을 보이게 하는 신호. 창이 관리자 권한이어도 같은 사용자가 보낼 수 있게 권한을 준다</summary>
public static class ShowSignal
{
    static string Name => FakeWindows.Own("Local\\RemoteNow.Show");
    public static EventWaitHandle Create()
    {
        try
        {
            var sec = new System.Security.AccessControl.EventWaitHandleSecurity();
            using var me = System.Security.Principal.WindowsIdentity.GetCurrent();
            sec.AddAccessRule(new(me.User, System.Security.AccessControl.EventWaitHandleRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            return EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, Name, out _, sec);
        }
        catch { return new EventWaitHandle(false, EventResetMode.AutoReset, Name); }
    }
    public static bool Send() { try { using var ev = EventWaitHandle.OpenExisting(Name); return ev.Set(); } catch { return false; } }
}

/// <summary>서버 쪽 전부 (설정 · 페어링 · 스트림 · HTTPS · 검색). 일반 · 관리자 모드는 창 프로세스 안에서, 서비스 모드는 에이전트 안에서 돈다</summary>
public sealed class Core : ICore
{
    public readonly Config Cfg; public readonly Auth Auth; public readonly Streamer Stream; public readonly Server Server;
    public Core(Config cfg)
    {
        Cfg = cfg; Auth = new Auth(cfg); Stream = new Streamer(cfg); Server = new Server(cfg, Auth, Stream);
        P2p = new P2p(cfg, Auth, () => Server.Fingerprint);
        Auth.Changed += () => Changed?.Invoke();
        Server.SessionsChanged += () => { Changed?.Invoke(); SyncLabs(); };
        Server.Watch.Changed += _ => Changed?.Invoke();
        Tweaks = new LabTweaks(Config.Dir);
    }
    public readonly LabTweaks Tweaks;
    public readonly P2p P2p;
    public event Action Changed;
    public void SetP2p(bool on, bool newCode = false)
    {
        Cfg.P2p = on;
        if (on && (newCode || string.IsNullOrEmpty(Cfg.P2pCode))) Cfg.P2pCode = RemoteNow.P2p.NewCode();
        Cfg.Save();
        if (on) P2p.Start(); else P2p.Stop();
        Log.Write("P2P: " + (on ? "켬" : "끔") + (newCode ? " (새 코드)" : ""));
        Changed?.Invoke();
    }

    public void Start()
    {
        // 앱이 강제로 끝나 되돌리지 못한 실험실 튜닝이 있으면 원래대로 (아직 연결이 없으므로)
        if (Tweaks.Active().Length > 0) { Log.Write("실험실: 지난번에 되돌리지 못한 값을 되돌림"); Tweaks.RevertAll(); }
        if (!OpenServer(true)) { var cts = _reopen = new CancellationTokenSource(); Task.Run(() => Reopen(cts.Token)); }
        if (!Program.Loopback)
        {
            Discovery.Start(Cfg, () => Server.Fingerprint);
            if (Native.IsAdmin) Firewall.Ensure(Cfg.Port);
        }
        Commands.WritePorts(Cfg);
        Task.Run(() => Stream.Available);   // 인코더 미리 확인
        if (Cfg.Upnp && !Program.Loopback) StartUpnp();
        if (Cfg.P2p) P2p.Start();
    }
    CancellationTokenSource _reopen; bool _portBusy;
    bool OpenServer(bool first)
    {
        try { Server.StartAsync().GetAwaiter().GetResult(); ServerError = null; _portBusy = false; return true; }
        catch (Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException) if (e is Microsoft.AspNetCore.Connections.AddressInUseException or System.Net.Sockets.SocketException { SocketErrorCode: System.Net.Sockets.SocketError.AddressAlreadyInUse or System.Net.Sockets.SocketError.AccessDenied }) _portBusy = true;
            ServerError = ex.Message; if (first) Log.Write($"서버를 열지 못함 (포트 {Cfg.Port}), 열릴 때까지 다시 해 봄: {ex.Message}");
            return false;
        }
    }
    /// <summary>실행 방식을 바꿀 때 새 에이전트는 옛 창이 아직 포트를 쥐고 있는 동안 켜진다. 한 번 실패했다고 포기하면 다음에 PC 를 켤 때까지 원격 접속이 끊긴다</summary>
    async Task Reopen(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(2000, ct); } catch { return; }
            if (!OpenServer(false)) continue;
            Log.Write($"포트 {Cfg.Port} 이(가) 비어 서버를 엶"); Changed?.Invoke(); return;
        }
    }
    int UpnpExt => Cfg.UpnpPort > 0 ? Cfg.UpnpPort : Cfg.Port;
    CancellationTokenSource _upnp;
    /// <summary>UPnP: 열고 20분마다 다시 (공유기 재부팅 · 임대 만료 대비)</summary>
    void StartUpnp()
    {
        _upnp?.Cancel(); var cts = _upnp = new CancellationTokenSource();
        Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                await Upnp.Map(Cfg.Port, UpnpExt); Changed?.Invoke();
                try { await Task.Delay(TimeSpan.FromMinutes(20), cts.Token); } catch { break; }
            }
        });
    }
    public void SetUpnp(bool on)
    {
        Cfg.Upnp = on; Cfg.Save();
        if (on) { Upnp.State = ""; StartUpnp(); } else { _upnp?.Cancel(); Upnp.Unmap(UpnpExt).ContinueWith(_ => Changed?.Invoke()); }   // 공유기를 기다리느라 창이 멈추지 않게
        Changed?.Invoke();
    }
    public void Stop() { _reopen?.Cancel(); Commands.RemovePorts(); P2p.Stop(); _upnp?.Cancel(); if (Cfg.Upnp) Upnp.Unmap(UpnpExt).Wait(5000); Discovery.Stop(); Server.Watch.StopAll(); Server.Drop(); Server.StopAsync().Wait(3000); lock (_labGate) { KeepAwake.Set(false); Tweaks.RevertAll(); } }
    public string ServerError;

    public Status GetStatus() => new()
    {
        Name = Cfg.HostName, Port = Cfg.Port, Pin = Auth.CurrentPin, PinExpires = Auth.PinExpires, Fingerprint = Server.Fingerprint,
        Mode = Program.Mode, Error = ServerError, Ffmpeg = Stream.Ffmpeg, Encoder = Stream.Ffmpeg == null ? "" : Stream.Known,
        Addresses = NetAddrs.All().Select(a => new Status.Addr { Ip = a.ip, Kind = a.kind, Name = a.name }).ToList(),
        PortBusy = _portBusy, MaxWidth = Cfg.MaxWidth, Devices = DeviceList(),
        Watches = Server.Watch.Live.Select(w => new Status.Watch { DeviceId = w.DeviceId, Device = w.Device, Since = w.Since, Mode = w.Mode }).ToList(),
        Sessions = Server.Sessions.Values.Where(s => s.Kind == "input").Select(s => new Status.Sess { Id = s.Id, Device = s.Device, Ip = s.Ip, Since = s.Since }).ToList(),
        Version = Program.Version, Labs = new(Cfg.Labs ?? new()), LabError = LabError, LabActive = Tweaks.Active().ToList(), NoPin = Cfg.NoPin, Upnp = Cfg.Upnp, UpnpState = Upnp.State, P2p = Cfg.P2p, P2pCode = Cfg.P2p ? Cfg.P2pCode : "", P2pState = P2p.State
    };
    List<Status.Dev> DeviceList() { lock (Cfg.Devices) return Cfg.Devices.Select(d => new Status.Dev { Id = d.Id, Name = d.Name, LastSeen = d.LastSeen, Hash = d.TokenHash, Paired = d.Paired }).ToList(); }
    public void NewPin() => Auth.NewPin();
    /// <summary>페어링을 지우면 지금 붙어 있는 것도 바로 끊는다 (잃어버린 폰이 연결된 채로 남지 않게)</summary>
    public void Forget(string id) { Auth.Forget(id); Server.Watch.Stop(id, "페어링 지움"); Server.Store.Forget(id); Server.Drop(id); }
    public void StopWatch(string deviceId) => Server.Watch.Stop(deviceId, "PC 에서 끔");
    public void Kick(string id) => Server.Kick(id);
    public void SetName(string name) { if (!string.IsNullOrWhiteSpace(name)) { Cfg.HostName = name.Trim(); Cfg.Save(); Changed?.Invoke(); } }
    public void SetNoPin(bool on) { Cfg.NoPin = on; Cfg.Save(); Log.Write(on ? "PIN 없이 연결: 켬" : "PIN 없이 연결: 끔"); Changed?.Invoke(); }
    public void SetQuality(int maxW, int fps, int kbps) { Cfg.MaxWidth = maxW; Cfg.Fps = fps; Cfg.Kbps = kbps; Cfg.Save(); }
    public static readonly string[] LabKeys = { "lab.lockOnDisconnect", "lab.idleFrames", "lab.keepAwake", "lab.lightVisuals", "lab.wifiPerf" };
    public void SetLab(string key, bool on)
    {
        if (!LabKeys.Contains(key)) return;
        Cfg.Labs = new Dictionary<string, bool>(Cfg.Labs ?? new()) { [key] = on };
        Cfg.Save();
        Log.Write($"실험실 {key} = {(on ? "켬" : "끔")}");
        if (!on || Server.Sessions.Values.Any(s => s.Kind == "input")) ApplyLabs();   // 끄면 바로 되돌림 · 연결 중에 켜면 바로 적용
        Changed?.Invoke();
    }

    /// <summary>실험실 › 모두 되돌리기: 실험 기능을 전부 끄고, 바꿔 둔 시스템 값을 원래대로</summary>
    public void RevertLabs()
    {
        Cfg.Labs = new Dictionary<string, bool>();
        Cfg.Save();
        Interlocked.Increment(ref _labGen);
        lock (_labGate) { KeepAwake.Set(false); LabError = Tweaks.RevertAll() ? null : Tweaks.LastError; }
        Log.Write("실험실: 모두 되돌림");
        Changed?.Invoke();
    }

    // ── 실험실 튜닝: 원격 조작 연결이 있을 때만. 연결이 모두 끝나면 5초 뒤 되돌림 (잠깐 끊겼다 다시 붙는 경우는 그대로) ──
    readonly object _labGate = new();
    int _labGen;
    public string LabError;
    void SyncLabs()
    {
        int gen = Interlocked.Increment(ref _labGen);
        bool active = Server.Sessions.Values.Any(s => s.Kind == "input");
        Task.Run(async () =>
        {
            if (!active) await Task.Delay(5000);
            if (gen == Volatile.Read(ref _labGen)) ApplyLabs();
        });
    }
    void ApplyLabs()
    {
        lock (_labGate)
        {
            bool active = Server.Sessions.Values.Any(s => s.Kind == "input");
            KeepAwake.Set(active && Cfg.Lab("lab.keepAwake"));
            string err = null;
            foreach (var k in LabTweaks.SystemKeys)
                if (!Tweaks.Set(k, active && Cfg.Lab(k))) err = Tweaks.LastError;
            LabError = err;
        }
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
            Remove();
            Run($"advfirewall firewall add rule name=\"FarHand\" dir=in action=allow program=\"{exe}\" protocol=TCP localport={port} profile=private,domain");
            Run($"advfirewall firewall add rule name=\"FarHand\" dir=in action=allow program=\"{exe}\" protocol=UDP localport={Discovery.Port} profile=private,domain");
        }
        catch (Exception ex) { Log.Write("방화벽 규칙 실패: " + ex.Message); }
    }
    /// <summary>새 이름 · 옛 이름의 규칙을 모두</summary>
    public static void Remove() { foreach (var n in new[] { "FarHand", "RemoteNow" }) try { Run($"advfirewall firewall delete rule name=\"{n}\""); } catch { } }
    static void Run(string a)
    {
        using var p = Process.Start(new ProcessStartInfo("netsh.exe", a) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
        p.StandardOutput.ReadToEnd(); p.WaitForExit(10000);
    }
}
