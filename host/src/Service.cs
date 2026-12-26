using System.Diagnostics;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;

namespace RemoteNow;

public sealed class Status
{
    public string Name { get; set; } public int Port { get; set; } public string Pin { get; set; } public DateTime PinExpires { get; set; }
    public string Fingerprint { get; set; } public string Mode { get; set; } public string Error { get; set; } public string Ffmpeg { get; set; }
    public string Encoder { get; set; } public string Version { get; set; }
    public Dictionary<string, bool> Labs { get; set; } = new();
    /// <summary>실험실 튜닝 마지막 오류 · 지금 바뀌어 있는 튜닝</summary>
    public string LabError { get; set; }
    public List<string> LabActive { get; set; } = new();
    /// <summary>PIN 없이 바로 연결이 켜져 있음</summary>
    public bool NoPin { get; set; }
    public bool Upnp { get; set; } public string UpnpState { get; set; }
    public bool P2p { get; set; } public string P2pCode { get; set; } public string P2pState { get; set; }
    /// <summary>포트를 다른 프로그램이 쓰고 있어 기다리는 중 (Error 의 글 대신 창이 자기 언어로 보여 줌)</summary>
    public bool PortBusy { get; set; }
    /// <summary>기본 화질 (1.8.2 부터). 0 = 옛 서비스</summary>
    public int MaxWidth { get; set; }
    /// <summary>기기가 지켜보고 있는 화면 부분 (1.8.0 부터: 옛 서비스는 주지 않음)</summary>
    public List<Watch> Watches { get; set; } = new();
    public sealed class Watch { public string DeviceId { get; set; } public string Device { get; set; } public DateTime Since { get; set; } public string Mode { get; set; } }
    public List<Addr> Addresses { get; set; } = new(); public List<Dev> Devices { get; set; } = new(); public List<Sess> Sessions { get; set; } = new();
    public sealed class Addr { public string Ip { get; set; } public string Kind { get; set; } public string Name { get; set; } }
    /// <summary>Hash · Paired: 서비스가 꺼져 창이 대신 연결을 받을 때도 같은 기기를 알아보게 (파이프는 이 사용자 · 관리자만 엶)</summary>
    public sealed class Dev { public string Id { get; set; } public string Name { get; set; } public DateTime LastSeen { get; set; } public string Hash { get; set; } public DateTime Paired { get; set; } }
    public sealed class Sess { public string Id { get; set; } public string Device { get; set; } public string Ip { get; set; } public DateTime Since { get; set; } }
}

/// <summary>창이 서버 쪽을 다루는 방법 (같은 프로세스의 Core, 또는 서비스 에이전트로 가는 파이프)</summary>
public interface ICore
{
    Status GetStatus();
    void NewPin(); void Forget(string id); void Kick(string id); void SetName(string name); void SetQuality(int maxW, int fps, int kbps);
    void SetLab(string key, bool on);
    void RevertLabs();
    void SetNoPin(bool on);
    void SetUpnp(bool on);
    void SetP2p(bool on, bool newCode = false);
    void StopWatch(string deviceId);
    event Action Changed;
}

/// <summary>에이전트 쪽 파이프 서버. 서비스를 설치한 사용자 · 관리자 · SYSTEM 만 열 수 있다</summary>
public static class PipeHost
{
    public static string Name => FakeWindows.Own("RemoteNow.Core");   // 옛 이름 그대로: 앱과 서비스가 서로 다른 버전이어도 이어지게
    public static void Run(Core core, CancellationToken ct)
    {
        var sec = new PipeSecurity();
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        if (!string.IsNullOrEmpty(core.Cfg.OwnerSid))
            try { sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(core.Cfg.OwnerSid), Program.Loopback ? PipeAccessRights.FullControl : PipeAccessRights.ReadWrite, AccessControlType.Allow)); } catch { }
        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream pipe = null;
            try
            {
                pipe = NamedPipeServerStreamAcl.Create(Name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, sec);
                pipe.WaitForConnectionAsync(ct).GetAwaiter().GetResult();
                var p = pipe; pipe = null;
                Task.Run(() => Serve(core, p, ct));
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { Log.Write("파이프 오류: " + ex.Message); Thread.Sleep(1000); }
            finally { pipe?.Dispose(); }
        }
    }

    static void Serve(Core core, NamedPipeServerStream pipe, CancellationToken ct)
    {
        using (pipe)
        using (var r = new StreamReader(pipe, Encoding.UTF8))
        using (var w = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true })
        {
            try
            {
                string line;
                while (!ct.IsCancellationRequested && (line = r.ReadLine()) != null)
                {
                    Do(core, System.Text.Json.Nodes.JsonNode.Parse(line));
                    w.WriteLine(JsonSerializer.Serialize(core.GetStatus()));
                }
            }
            catch { }
        }
    }

    public static void Do(Core core, System.Text.Json.Nodes.JsonNode n)
    {
        switch ((string)n?["op"])
        {
            case "newpin": core.NewPin(); break;
            case "test.screens": Screens.TestTurned = Program.TestScreen != null; break;
            case "lang": I18n.Init((string)n["v"] == "en" ? "en" : "ko"); break;   // 상태 글 (P2P · UPnP) 을 창의 언어로
            case "forget": core.Forget((string)n["id"]); break;
            case "kick": core.Kick((string)n["id"]); break;
            case "name": core.SetName((string)n["name"]); break;
            case "quality": core.SetQuality((int?)n["w"] ?? 1920, (int?)n["fps"] ?? 60, (int?)n["kbps"] ?? 12000); break;
            case "lab": core.SetLab((string)n["key"], (bool?)n["on"] ?? false); break;
            case "labrevert": core.RevertLabs(); break;
            case "nopin": core.SetNoPin((bool?)n["on"] ?? false); break;
            case "upnp": core.SetUpnp((bool?)n["on"] ?? false); break;
            case "watchstop": core.StopWatch((string)n["id"]); break;
            case "p2p": core.SetP2p((bool?)n["on"] ?? false, (bool?)n["renew"] ?? false); break;
        }
    }
}

/// <summary>창 쪽: 서비스 에이전트에 파이프로 묻는다 (1초마다 상태)</summary>
public sealed class PipeCore : ICore
{
    NamedPipeClientStream _p; StreamReader _r; StreamWriter _w; Status _last = new() { Mode = "system" };
    readonly object _gate = new();
    public event Action Changed;
    readonly System.Threading.Timer _t;
    public PipeCore() { _t = new System.Threading.Timer(_ => { var s = Ask(new { op = "status" }); if (s != null) { Mirror(s); Changed?.Invoke(); } }, null, 0, 1000); }

    string _mirrored;
    /// <summary>서비스가 도중에 꺼지면 창이 대신 연결을 받는다 (WatchBoot). 그때 지운 기기가 다시 들어오거나, 새로 페어링한 기기가 쫓겨나지 않게 창 쪽 설정도 맞춰 둠</summary>
    void Mirror(Status s)
    {
        if (string.IsNullOrEmpty(s.Version) || s.Devices.Any(d => string.IsNullOrEmpty(d.Hash))) return;   // 1.8.0 까지의 서비스는 주지 않음
        string sig = JsonSerializer.Serialize(new { s.Name, s.Port, s.NoPin, s.Upnp, s.P2p, s.P2pCode, d = s.Devices.Select(d => d.Id) });
        if (sig == _mirrored) return;
        try { var c = Config.Load(); Apply(c, s); c.Save(); _mirrored = sig; } catch (Exception ex) { Log.Write("창 쪽 설정 맞추기: " + ex.Message); }
    }
    public static void Apply(Config c, Status s)
    {
        c.HostName = s.Name; c.Port = s.Port; c.NoPin = s.NoPin; c.Upnp = s.Upnp; c.P2p = s.P2p; if (!string.IsNullOrEmpty(s.P2pCode)) c.P2pCode = s.P2pCode;
        lock (c.Devices) { c.Devices.Clear(); c.Devices.AddRange(s.Devices.Select(d => new PairedDevice { Id = d.Id, Name = d.Name, TokenHash = d.Hash, Paired = d.Paired, LastSeen = d.LastSeen })); }
    }

    Status Ask(object req)
    {
        lock (_gate)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (_p == null || !_p.IsConnected)
                    {
                        _p?.Dispose();
                        _p = new NamedPipeClientStream(".", PipeHost.Name, PipeDirection.InOut);
                        _p.Connect(1500);
                        _r = new StreamReader(_p, Encoding.UTF8); _w = new StreamWriter(_p, new UTF8Encoding(false)) { AutoFlush = true };
                        _w.WriteLine(JsonSerializer.Serialize(new { op = "lang", v = I18n.English ? "en" : "ko" })); if (_r.ReadLine() == null) throw new IOException("closed");
                    }
                    _w.WriteLine(JsonSerializer.Serialize(req));
                    var line = _r.ReadLine();
                    if (line == null) throw new IOException("closed");
                    _last = JsonSerializer.Deserialize<Status>(line);
                    return _last;
                }
                catch (Exception ex)
                {
                    try { _p?.Dispose(); } catch { }
                    _p = null;
                    _last = new Status { Mode = "system", Error = I18n.T("서비스 에이전트에 연결하지 못함: ") + ex.Message, Name = _last?.Name, Port = _last?.Port ?? 0 };
                }
            }
            return null;
        }
    }
    public Status GetStatus() { lock (_gate) return _last; }
    public void NewPin() => Ask(new { op = "newpin" });
    public void Forget(string id) => Ask(new { op = "forget", id });
    public void Kick(string id) => Ask(new { op = "kick", id });
    public void SetName(string name) => Ask(new { op = "name", name });
    public void SetQuality(int w, int fps, int kbps) => Ask(new { op = "quality", w, fps, kbps });
    public void SetLab(string key, bool on) => Ask(new { op = "lab", key, on });
    public void RevertLabs() => Ask(new { op = "labrevert" });
    public void SetNoPin(bool on) => Ask(new { op = "nopin", on });
    public void SetUpnp(bool on) => Ask(new { op = "upnp", on });
    public void StopWatch(string deviceId) => Ask(new { op = "watchstop", id = deviceId });
    public void SetP2p(bool on, bool newCode = false) => Ask(new { op = "p2p", on, renew = newCode });
}

/// <summary>SYSTEM 에이전트 (서비스가 사용자 세션에 띄움)</summary>
public static class Agent
{
    public static int Run()
    {
        using var m = new Mutex(true, "Global\\RemoteNow.Agent", out bool first);
        if (!first) return 0;
        var cfg = Config.Load();
        Program.OwnerProfile = cfg.OwnerProfile;
        var core = new Core(cfg);
        core.Start();
        Log.Write($"에이전트 시작 (세션 {Process.GetCurrentProcess().SessionId}, SYSTEM={Native.IsSystem})");
        var cts = new CancellationTokenSource();
        using var stop = new EventWaitHandle(false, EventResetMode.ManualReset, "Global\\RemoteNow.AgentStop." + Process.GetCurrentProcess().SessionId);
        new Thread(() => PipeHost.Run(core, cts.Token)) { IsBackground = true }.Start();
        stop.WaitOne();
        cts.Cancel();
        core.Stop();
        Log.Write("에이전트 끝");
        return 0;
    }
}

/// <summary>Windows 서비스: 콘솔 세션이 바뀌면(로그온 · 사용자 전환 · 원격 세션 끝) 그 세션에 에이전트를 다시 띄운다</summary>
public sealed class AgentService : ServiceBase
{
    Thread _t; volatile bool _stop; Native.Child _agent; uint _session = uint.MaxValue;
    /// <summary>서비스가 아니라 작업 스케줄러 '부팅 시' 작업(--boot)으로 실행 중</summary>
    public bool ViaTask;
    public AgentService() { ServiceName = Program.ServiceName; CanStop = true; CanShutdown = true; }
    /// <summary>--boot: 서비스 관리자 없이 같은 감시 루프를 이 스레드에서 돈다 (작업을 지우거나 stop-boot 파일이 생기면 끝)</summary>
    public void RunBlocking() { ViaTask = true; _stop = false; Loop(); }

    protected override void OnStart(string[] args) { _stop = false; _t = new Thread(Loop) { IsBackground = true }; _t.Start(); }
    readonly object _gate = new();
    protected override void OnStop() { _stop = true; lock (_gate) StopAgent(); }   // 그사이 감시 루프가 새 에이전트를 띄워 두고 끝나지 않게
    protected override void OnShutdown() => OnStop();

    int _missing;
    /// <summary>앱을 지웠는데 서비스만 남으면 안 된다 (원격으로 SYSTEM 조작이 열린 채) → 등록한 앱 exe 가 2분 넘게 없으면 스스로 해제</summary>
    bool AppGone()
    {
        try
        {
            var c = Config.Load();
            if (!BootParts.AppRemoved(c.InstallPath)) { _missing = 0; return false; }
            return ++_missing > 120;
        }
        catch { return false; }
    }

    void Loop()
    {
        while (!_stop)
        {
            if (AppGone())
            {
                Log.Write("앱이 지워져서 " + (ViaTask ? "부팅 작업" : "서비스") + "을 해제함");
                StopAgent();
                if (ViaTask) BootTask.Delete();
                else try { using var p = Process.Start(new ProcessStartInfo("sc.exe", $"delete {Program.ServiceName}") { CreateNoWindow = true, UseShellExecute = false }); p.WaitForExit(10000); } catch { }
                try { Firewall.Remove(); } catch { }
                if (!ViaTask) Stop();
                return;
            }
            if (ViaTask && File.Exists(BootTask.StopFile)) { Log.Write("부팅 작업 끝 (해제 · 업데이트)"); StopAgent(); return; }
            try
            {
                uint s = Native.WTSGetActiveConsoleSessionId();
                lock (_gate) if (!_stop && s != uint.MaxValue && (s != _session || _agent == null || _agent.HasExited))
                {
                    StopAgent();
                    var tok = Native.SystemTokenForSession(s);
                    try { _agent = Native.Start(Environment.ProcessPath, "--agent", "winsta0\\Default", tok); _session = s; }
                    finally { Native.CloseHandle(tok); }
                    Log.Write($"에이전트를 세션 {s} 에 띄움 (pid {_agent.Pid})");
                }
            }
            catch (Exception ex) { Log.Write("에이전트 시작 실패: " + ex.Message); Thread.Sleep(4000); }
            Thread.Sleep(1000);
        }
    }

    void StopAgent()
    {
        if (_agent == null) return;
        try
        {
            if (EventWaitHandle.TryOpenExisting("Global\\RemoteNow.AgentStop." + _session, out var ev)) { ev.Set(); ev.Dispose(); }
            for (int i = 0; i < 30 && !_agent.HasExited; i++) Thread.Sleep(100);
        }
        catch { }
        _agent.Dispose(); _agent = null;
    }
}

/// <summary>서비스 등록 · 해제 (관리자 프로세스에서). exe 는 관리자만 쓸 수 있는 ProgramData\RemoteNow\bin 으로 복사해서 등록한다</summary>
public static class ServiceSetup
{
    public static bool Installed { get { if (FakeWindows.On) return FakeWindows.S.Service; try { using var s = new ServiceController(Program.ServiceName); _ = s.Status; return true; } catch { return false; } } }
    public static bool Running { get { if (FakeWindows.On) return FakeWindows.S.Service && FakeWindows.AgentAlive; try { using var s = new ServiceController(Program.ServiceName); return s.Status == ServiceControllerStatus.Running; } catch { return false; } } }
    public static string ServiceExe => Path.Combine(Program.ServiceDir, "bin", "RemoteNow.exe");

    static int Sc(string a) { using var p = Process.Start(new ProcessStartInfo("sc.exe", a) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(20000); return p.ExitCode; }

    /// <summary>등록 과정에서 Windows 를 건드리는 일들 (시험에서는 가짜로 바꿔 끼움)</summary>
    public class Ops
    {
        public virtual bool HasService => Installed;
        public virtual bool HasTask => BootTask.Exists;
        public virtual void StopService() { Sc($"stop {Program.ServiceName}"); for (int i = 0; i < 50 && Running; i++) Thread.Sleep(200); }
        public virtual void StopTask() => BootTask.StopRunning();
        public virtual bool CopyExe() => ReplaceFile(Environment.ProcessPath, ServiceExe);
        public virtual bool MakeTask() => BootTask.Create(ServiceExe);
        public virtual bool StartTask() => BootTask.Start();
        public virtual void DeleteTask() => BootTask.Delete();
        public virtual bool MakeService()
        {
            bool ok = Sc($"{(Installed ? "config" : "create")} {Program.ServiceName} binPath= \"\\\"{ServiceExe}\\\" --service\" start= auto DisplayName= \"FarHand\"") == 0;
            Sc($"description {Program.ServiceName} \"FarHand 원격 데스크톱 (관리자 · UAC · 잠금 화면까지)\"");
            Sc($"failure {Program.ServiceName} reset= 86400 actions= restart/2000/restart/5000/restart/10000");
            return ok;
        }
        public virtual bool StartService() => Sc($"start {Program.ServiceName}") == 0;
        public virtual void DeleteService() => Sc($"delete {Program.ServiceName}");
    }

    /// <summary>쓰던 것을 멈추고 새것으로 바꿔 켬. 어디서든 실패하면 쓰던 것을 다시 켠다 (멀리서 접속하는 PC 가 아무것도 돌지 않는 채로 남지 않게)</summary>
    public static bool Swap(Ops o, bool viaTask, Action settings)
    {
        bool svc = o.HasService, task = o.HasTask, ok = false, made = false;
        try
        {
            if (svc) o.StopService();
            if (task) o.StopTask();
            settings();
            if (!o.CopyExe()) Log.Write("서비스 쪽 파일을 새 버전으로 바꾸지 못함");
            else { made = viaTask ? o.MakeTask() : o.MakeService(); ok = made && (viaTask ? o.StartTask() : o.StartService()); }
        }
        catch (Exception ex) { Log.Write("등록 중 오류: " + ex.Message); }
        try
        {
            if (ok) { if (viaTask && svc) o.DeleteService(); if (!viaTask && task) o.DeleteTask(); return true; }
            if (made && viaTask && !task) o.DeleteTask();
            if (made && !viaTask && !svc) o.DeleteService();
            if (svc) o.StartService(); else if (task) o.StartTask();
            if (svc || task) Log.Write("쓰던 방식을 다시 켬");
        }
        catch (Exception ex) { Log.Write("등록 뒤 정리: " + ex.Message); }
        return ok;
    }

    static bool SameFile(string a, string b)
    {
        try { if (new FileInfo(a).Length != new FileInfo(b).Length) return false; using var x = File.OpenRead(a); using var y = File.OpenRead(b); return System.Security.Cryptography.SHA256.HashData(x).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(y)); }
        catch { return false; }
    }
    /// <summary>쓰는 중이면 조금 기다리고, 그래도 안 되면 옛 파일의 이름을 바꿔 자리를 비움 (돌고 있는 exe 도 이름은 바뀜). 정말 바뀌었는지 확인해서 알려 줌</summary>
    public static bool ReplaceFile(string from, string to, int tries = 20)
    {
        foreach (var f in Directory.GetFiles(Path.GetDirectoryName(to), Path.GetFileName(to) + ".old*")) try { File.Delete(f); } catch { }
        for (int i = 0; i < tries; i++) { try { File.Copy(from, to, true); break; } catch { Thread.Sleep(300); } }
        if (SameFile(from, to)) return true;
        string old = to + ".old" + DateTime.UtcNow.Ticks;
        try { File.Move(to, old); } catch (Exception ex) { Log.Write("옛 파일을 비키지 못함: " + ex.Message); return false; }
        try { File.Copy(from, to, true); } catch (Exception ex) { Log.Write("복사 실패: " + ex.Message); }
        if (SameFile(from, to)) return true;
        try { File.Move(old, to, true); } catch { }
        return false;
    }

    /// <summary>
    /// SYSTEM 이 돌리는 FFmpeg 는 관리자만 쓸 수 있는 폴더의 사본으로: 사용자 폴더의 것을 그대로 쓰면 이 계정으로 도는 아무 프로그램이나 그 파일을 바꿔 SYSTEM 권한을 얻을 수 있다.
    /// 돌려주는 값 = 사본의 경로, 원본이 없으면 "". 복사하지 못하면 예외 (쓰던 서비스를 건드리기 전에 부름)
    /// </summary>
    public static string GuardFfmpeg(string from, string bin)
    {
        if (string.IsNullOrEmpty(from) || !File.Exists(from)) return Directory.Exists(bin) ? Directory.GetFiles(bin, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault() ?? "" : "";
        var files = new List<string> { from }; files.AddRange(Directory.GetFiles(Path.GetDirectoryName(from), "*.dll"));
        foreach (var d in Directory.GetDirectories(bin, "ffmpeg-*")) if (files.All(f => SameFile(f, Path.Combine(d, Path.GetFileName(f))))) return Path.Combine(d, "ffmpeg.exe");
        var dir = Path.Combine(bin, "ffmpeg-" + DateTime.UtcNow.Ticks); Directory.CreateDirectory(dir);
        try { foreach (var f in files) File.Copy(f, Path.Combine(dir, Path.GetFileName(f))); }
        catch { try { Directory.Delete(dir, true); } catch { } throw; }
        return Path.Combine(dir, "ffmpeg.exe");
    }
    static void DropOldFfmpeg(string keep, string bin)
    {
        foreach (var d in Directory.GetDirectories(bin, "ffmpeg-*")) if (!string.Equals(d, Path.GetDirectoryName(keep), StringComparison.OrdinalIgnoreCase)) try { Directory.Delete(d, true); } catch { }
    }

    /// <summary>서비스 폴더는 관리자 · SYSTEM 만. 누가 먼저 만들어 두었더라도 주인까지 바꿔서, 그 사람이 권한을 되돌리지 못하게</summary>
    static void LockDown(string dir)
    {
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var acl = new DirectorySecurity();
        acl.SetAccessRuleProtection(true, false);
        foreach (var who in new[] { new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), admins })
            acl.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(dir).SetAccessControl(acl);
        try { var own = new DirectorySecurity(); own.SetOwner(admins); new DirectoryInfo(dir).SetAccessControl(own); } catch (Exception ex) { Log.Write("폴더 주인 바꾸기: " + ex.Message); }
        foreach (var e in new DirectoryInfo(dir).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
            try
            {
                if (e is DirectoryInfo sub) { var a = new DirectorySecurity(); a.SetOwner(admins); a.SetAccessRuleProtection(false, false); sub.SetAccessControl(a); }
                else if (e is FileInfo f) { var a = new FileSecurity(); a.SetOwner(admins); a.SetAccessRuleProtection(false, false); f.SetAccessControl(a); }
            }
            catch (Exception ex) { Log.Write("권한 정리 " + e.Name + ": " + ex.Message); }
    }

    /// <summary>--install-service : 지금 사용자의 설정 · 인증서 · 페어링을 서비스 폴더로 옮기고 등록 · 시작</summary>
    public static bool Install(string[] args) => Install(args, false);

    /// <summary>viaTask: 서비스 대신 작업 스케줄러 '부팅 시 · SYSTEM' 작업으로 (잠금 화면부터 실행)</summary>
    public static bool Install(string[] args, bool viaTask)
    {
        if (!Native.IsAdmin) return false;
        try
        {
            string dir = Program.ServiceDir, bin = Path.Combine(dir, "bin"), mine = Config.Dir;
            Directory.CreateDirectory(bin);
            LockDown(dir);

            var user = Config.Load();   // 이 관리자 프로세스도 같은 사용자 → 사용자 설정
            string ff = GuardFfmpeg(new Streamer(user).Ffmpeg, bin);
            var ops = new Ops(); bool live = ops.HasService || ops.HasTask; Config svc = null;
            bool ok = Swap(ops, viaTask, () =>
            {
                svc = Handover(user, mine, dir, live, viaTask, ff);
                Firewall.Ensure(svc.Port);
            });
            Log.Write((viaTask ? "부팅 작업 등록" : "서비스 등록") + (ok ? "" : " (실패)"));
            if (!ok) return false;
            DropOldFfmpeg(ff, bin);
            user.RunMode = svc.RunMode; user.InstallPath = svc.InstallPath; user.Save();
            return true;
        }
        catch (Exception ex) { Log.Write("서비스 등록 실패: " + ex.Message); return false; }
    }

    /// <summary>
    /// 창 쪽 설정(mine)과 서비스 쪽 설정(dir)을 맞춰 서비스 쪽에 씀. 서비스 쪽을 쓰던 중이면 화질 · 이름 · 보안 · P2P 코드 · 기기는 그쪽 것이 진짜다
    /// (예전에는 창 쪽의 옛 사본으로 덮어써서, 서비스를 업데이트하면 P2P 코드가 바뀌고 · 지운 기기가 되살아나고 · 꺼 둔 'PIN 없이 연결' 이 다시 켜졌다)
    /// </summary>
    public static Config Handover(Config user, string mine, string dir, bool live, bool viaTask, string ffmpeg)
    {
        string svcFile = Path.Combine(dir, "config.json");
        if (File.Exists(svcFile) && (live || user.RunMode is "service" or "boottask"))
        {
            var was = Config.LoadFrom(dir);
            if (!was.Fresh) { user.TakeServer(was, File.GetLastWriteTime(svcFile)); Log.Write($"서비스 쪽 설정을 이어받음 (기기 {was.Devices.Count}개)"); }
        }
        user.OwnerSid = WindowsIdentity.GetCurrent().User?.Value ?? "";
        user.OwnerProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(user.DownloadDir)) user.DownloadDir = Program.DownloadDir(user);
        user.SaveTo(mine);
        // 인증서도 서비스 쪽 것이 있으면 그대로 둠 (지문이 바뀌면 기기들이 '인증서가 바뀌었다' 경고를 띄움)
        foreach (var f in new[] { "remotenow.pfx", "remotenow.key" })
            if (File.Exists(Path.Combine(mine, f)) && !File.Exists(Path.Combine(dir, f))) File.Copy(Path.Combine(mine, f), Path.Combine(dir, f), true);
        DeviceStore.Merge(mine, dir);
        var svc = user.Copy(); svc.RunMode = viaTask ? "boottask" : "service"; svc.InstallPath = Environment.ProcessPath; svc.FfmpegPath = ffmpeg;
        svc.HostTokens = new(); svc.SaveTo(dir);
        return svc;
    }
    /// <summary>서비스를 그만 쓸 때: 그쪽에서 바뀐 서버 설정 · 기기를 창 쪽으로 (창에서만 쓰는 언어 · 다른 PC 의 페어링은 그대로)</summary>
    public static void TakeBack(string dir, string mine)
    {
        string svcFile = Path.Combine(dir, "config.json"); if (!File.Exists(svcFile)) return;
        var user = Config.LoadFrom(mine); bool used = user.RunMode is "service" or "boottask";
        if (used && Config.LoadFrom(dir) is { Fresh: false } was) user.TakeServer(was, File.GetLastWriteTime(svcFile));
        user.RunMode = "admin"; user.SaveTo(mine);
        DeviceStore.Merge(dir, mine);
    }

    /// <summary>--uninstall-service : 서비스 쪽 페어링 · 설정을 사용자 쪽으로 되돌리고 해제</summary>
    public static bool Uninstall()
    {
        if (!Native.IsAdmin) return false;
        try
        {
            if (Installed)
            {
                Sc($"stop {Program.ServiceName}");
                for (int i = 0; i < 50 && Running; i++) Thread.Sleep(200);
                Sc($"delete {Program.ServiceName}");
            }
            BootTask.StopRunning();
            BootTask.Delete();
            LabTweaks.RevertDir(Program.ServiceDir);   // 에이전트가 바꿔 둔 실험실 값이 남아 있으면 원래대로
            TakeBack(Program.ServiceDir, Config.Dir);
            Log.Write("서비스 해제");
            return true;
        }
        catch (Exception ex) { Log.Write("서비스 해제 실패: " + ex.Message); return false; }
    }

    /// <summary>창(일반 권한)에서 관리자 권한 RemoteNow 로 등록 · 해제를 시킨다 (UAC 확인)</summary>
    public static bool RunElevated(string arg)
    {
        if (FakeWindows.On) return FakeWindows.Elevated(arg);
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath, arg) { UseShellExecute = true, Verb = "runas" });
            for (int i = 0; i < 6000 && !p.WaitForExit(50); i++) Application.DoEvents();   // 몇십 초 걸려도 창이 '응답 없음' 이 되지 않게. 등록이 다 끝난 결과로 판단 (예전에는 1분이 넘으면 실패로 봄)
            return p.HasExited && p.ExitCode == 0;
        }
        catch { return false; }
    }
}

/// <summary>
/// 작업 스케줄러 '부팅 시' 작업 (SYSTEM · 가장 높은 권한): 서비스 대신 쓰는 방식. Windows 가 켜지면 로그인 전에 실행되어
/// 콘솔 세션(잠금 화면)에 에이전트를 띄운다 → 부팅 직후 잠금 화면부터 원격 연결 · 입력 가능. exe 는 관리자만 쓸 수 있는 ProgramData\RemoteNow\bin
/// </summary>
public static class BootParts
{
    /// <summary>서비스 · 부팅 작업은 등록할 때 적은 앱 exe 가 2분 넘게 없으면 스스로 해제된다. 그래서 새 버전으로 다시 등록할 때까지(= 적힌 exe 가 지금 exe 가 될 때까지) 옛 exe 를 남겨 둔다.
    /// 일반 권한에서는 SYSTEM 작업이 보이지 않으므로(BootTask.Exists = false) 설정에 적힌 실행 방식도 본다</summary>
    public static bool NeedsOldExe(Config c, string me, bool seen) =>
        (seen || c.RunMode is "service" or "boottask") && !string.IsNullOrEmpty(c.InstallPath) && !string.Equals(c.InstallPath, me, StringComparison.OrdinalIgnoreCase);
    /// <summary>로그인 화면부터 켜 두기로 했는데 돌고 있지 않음</summary>
    public static bool Lost(Config c, bool running) => c.RunMode is "service" or "boottask" && !running;
    /// <summary>등록한 앱이 정말 지워졌는지. 앱이 있던 드라이브가 통째로 안 보이면 (로그인해야 풀리는 BitLocker · 뺀 외장 디스크 · 늦게 붙는 디스크) 지운 것이 아니다</summary>
    public static bool AppRemoved(string installPath)
    {
        if (string.IsNullOrEmpty(installPath)) return false;
        string root = Path.GetPathRoot(installPath), dir = Path.GetDirectoryName(installPath);
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return false;
        // 업데이트가 도중에 멈춰 exe 만 없는 것은 지운 것이 아니다: 설치 기록이나 밀어 둔 옛 파일이 아직 있음
        if (File.Exists(Path.Combine(dir, "uninstall.dat")) || File.Exists(Path.Combine(dir, "FarHand.exe.old"))) return false;
        return !File.Exists(installPath) && !File.Exists(Path.Combine(dir, "FarHand.exe"));
    }
    /// <summary>지금 쓰는 '로그인 화면부터' 방식. 일반 권한에서는 SYSTEM 작업이 보이지 않으므로 (있어도 '없음' 으로 나옴) 설정에 적힌 것 · 돌고 있는 에이전트로 앎</summary>
    public static string Kind(Config c, bool service, bool taskSeen, bool agentUp) => service ? "service" : c.RunMode == "boottask" || taskSeen || agentUp ? "boottask" : null;
}

public static class BootTask
{
    public const string Name = "RemoteNow Boot";   // 옛 이름 그대로 (이미 등록된 작업)
    public static string StopFile => Path.Combine(Program.ServiceDir, "stop-boot");
    static int Run(string a)
    {
        try { using var p = Process.Start(new ProcessStartInfo("schtasks.exe", a) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(15000); return p.ExitCode; }
        catch { return -1; }
    }
    public static bool Exists => !FakeWindows.On && Run($"/Query /TN \"{Name}\"") == 0;   // 시험에서는 늘 '안 보임' (일반 권한에서 SYSTEM 작업이 그렇듯이)
    public static void Delete() { if (Exists) Run($"/Delete /F /TN \"{Name}\""); }
    public static bool Start() { try { File.Delete(StopFile); } catch { } return Run($"/Run /TN \"{Name}\"") == 0; }
    /// <summary>에이전트 파이프가 열려 있는지 (부팅 작업 · 서비스 어느 쪽이든)</summary>
    public static bool AgentUp => File.Exists(@"\\.\pipe\" + PipeHost.Name);

    /// <summary>(관리자) 돌고 있는 부팅 작업을 멈춘다: stop-boot 파일 → 감시 루프가 에이전트를 끄고 끝냄 → 그래도 남으면 /End</summary>
    public static void StopRunning()
    {
        if (!Exists) return;
        try { Directory.CreateDirectory(Program.ServiceDir); File.WriteAllText(StopFile, "stop"); } catch { }
        for (int i = 0; i < 40 && AgentUp; i++) Thread.Sleep(200);
        Thread.Sleep(1200);
        Run($"/End /TN \"{Name}\"");
        try { File.Delete(StopFile); } catch { }
    }

    public static bool Create(string exe)
    {
        string E(string x) => System.Security.SecurityElement.Escape(x ?? "");
        string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>RemoteNow: Windows 가 켜지면 로그인 전(잠금 화면)부터 실행 (SYSTEM)</Description></RegistrationInfo>
  <Triggers><BootTrigger><Enabled>true</Enabled></BootTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority><StartWhenAvailable>true</StartWhenAvailable><RestartOnFailure><Interval>PT1M</Interval><Count>3</Count></RestartOnFailure></Settings>
  <Actions Context=""Author""><Exec><Command>{E(exe)}</Command><Arguments>--boot</Arguments><WorkingDirectory>{E(Path.GetDirectoryName(exe))}</WorkingDirectory></Exec></Actions>
</Task>";
        string f = Path.Combine(Path.GetTempPath(), "remotenow_boot_" + Guid.NewGuid().ToString("N") + ".xml");
        try { File.WriteAllText(f, xml, Encoding.Unicode); return Run($"/Create /F /TN \"{Name}\" /XML \"{f}\"") == 0; }
        finally { try { File.Delete(f); } catch { } }
    }
}

/// <summary>Windows 시작 시 실행: 일반 = HKCU Run, 관리자 = 로그온 작업(가장 높은 권한, UAC 없음), 서비스 = 서비스 + 창은 HKCU Run (트레이)</summary>
public static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string TaskName = "RemoteNow";   // 옛 이름 그대로: 다시 만들면 같은 자리에 덮어씀

    public static void SetRun(bool on)
    {
        if (FakeWindows.On) { FakeWindows.Set(s => s.Run = on); return; }
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue("FarHand", $"\"{Environment.ProcessPath}\" --tray"); else k.DeleteValue("FarHand", false);
    }
    public static bool RunSet { get { if (FakeWindows.On) return FakeWindows.S.Run; using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("FarHand") != null; } }

    static int Run(string file, string a) { using var p = Process.Start(new ProcessStartInfo(file, a) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(15000); return p.ExitCode; }
    public static bool TaskExists => FakeWindows.On ? FakeWindows.S.Logon : Run("schtasks.exe", $"/Query /TN \"{TaskName}\"") == 0;
    public static bool RunTask() => FakeWindows.On ? FakeWindows.RunLogon() : Run("schtasks.exe", $"/Run /TN \"{TaskName}\"") == 0;
    public static void DeleteTask() => Run("schtasks.exe", $"/Delete /F /TN \"{TaskName}\"");

    /// <summary>(관리자 프로세스에서) 로그온 때 가장 높은 권한으로 창을 띄우는 작업. 사용자가 일반 권한에서도 실행할 수 있게 SD 를 준다</summary>
    public static bool CreateTask()
    {
        string E(string s) => System.Security.SecurityElement.Escape(s ?? "");
        string user = WindowsIdentity.GetCurrent().Name;
        string sid = WindowsIdentity.GetCurrent().User?.Value;
        string sd = sid == null ? "" : $"<SecurityDescriptor>D:(A;;FA;;;BA)(A;;FA;;;SY)(A;;GRGX;;;{sid})</SecurityDescriptor>";
        string exe = Environment.ProcessPath;
        string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>RemoteNow: 로그온하면 관리자 권한으로 실행 (UAC 창 없음)</Description>{sd}</RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{E(user)}</UserId><Delay>PT0S</Delay></LogonTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>{E(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings>
  <Actions Context=""Author""><Exec><Command>{E(exe)}</Command><Arguments>--tray</Arguments><WorkingDirectory>{E(Path.GetDirectoryName(exe))}</WorkingDirectory></Exec></Actions>
</Task>";
        string f = Path.Combine(Path.GetTempPath(), "remotenow_task_" + Guid.NewGuid().ToString("N") + ".xml");
        try { File.WriteAllText(f, xml, Encoding.Unicode); return Run("schtasks.exe", $"/Create /F /TN \"{TaskName}\" /XML \"{f}\"") == 0; }
        finally { try { File.Delete(f); } catch { } }
    }

    /// <summary>작업의 실행 파일이 지금 exe 인지</summary>
    public static bool TaskPointsHere() => TaskPointsHere(out _);
    public static bool TaskPointsHere(out bool oldExe)
    {
        oldExe = false; if (FakeWindows.On) return true;
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{TaskName}\" /XML") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
            var x = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000);
            var m = System.Text.RegularExpressions.Regex.Match(x, @"<Command>\s*""?([^<""]+?)""?\s*</Command>");
            if (!m.Success) return false;
            string to = Path.GetFullPath(m.Groups[1].Value), me = Path.GetFullPath(Environment.ProcessPath);
            // 옛 이름의 exe(같은 폴더)를 부르는 작업도 내 것: 그 exe 가 이 앱으로 넘겨준다
            oldExe = string.Equals(to, Path.Combine(Path.GetDirectoryName(me), "RemoteNow.exe"), StringComparison.OrdinalIgnoreCase) && File.Exists(to);
            return oldExe || string.Equals(to, me, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}
