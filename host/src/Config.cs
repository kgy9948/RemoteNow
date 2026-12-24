using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace RemoteNow;

public sealed class PairedDevice
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string TokenHash { get; set; }
    public DateTime Paired { get; set; }
    public DateTime LastSeen { get; set; }
}

/// <summary>설정 (%APPDATA%\RemoteNow\config.json). 서비스 모드의 SYSTEM 에이전트도 같은 폴더(--cfgdir)를 쓴다</summary>
public sealed class Config
{
    public int Port { get; set; } = 48300;
    public string HostName { get; set; } = Environment.MachineName;
    /// <summary>실행 방식: normal · admin(UAC) · service(관리자 · 서비스, UAC · 잠금 화면까지)</summary>
    public string RunMode { get; set; } = "normal";
    public bool StartWithWindows { get; set; } = true;
    public string FfmpegPath { get; set; } = "";
    public string Encoder { get; set; } = "auto";
    public int MaxWidth { get; set; } = 1920;
    public int Fps { get; set; } = 60;
    public int Kbps { get; set; } = 12000;
    public string Language { get; set; } = "auto";
    /// <summary>앱을 켤 때 부팅 애니메이션 보기</summary>
    public bool BootAnim { get; set; } = true;
    /// <summary>업데이트한 뒤 다시 켜기</summary>
    [System.Text.Json.Serialization.JsonPropertyName("update.relaunch")] public bool Relaunch { get; set; } = true;
    /// <summary>받은 파일 폴더 (비우면 다운로드\RemoteNow)</summary>
    public string DownloadDir { get; set; } = "";
    /// <summary>서비스 모드: 설치한 사용자 (파이프 접근 · 다운로드 폴더 · FFmpeg 찾기)</summary>
    public string OwnerSid { get; set; } = "";
    public string OwnerProfile { get; set; } = "";
    /// <summary>서비스 모드: 서비스를 등록한 앱 exe. 이 파일이 없어지면(앱 삭제) 서비스가 스스로 해제된다</summary>
    public string InstallPath { get; set; } = "";
    public List<PairedDevice> Devices { get; set; } = new();
    /// <summary>Windows 클라이언트가 기억하는 PC 들 (주소 → 인증서 지문)</summary>
    public Dictionary<string, string> KnownHosts { get; set; } = new();
    /// <summary>Windows 클라이언트의 페어링 토큰 (PC 인증서 지문 → 토큰). 주소가 달라도 같은 PC 면 그대로 씀</summary>
    public Dictionary<string, string> HostTokens { get; set; } = new();
    /// <summary>Windows 클라이언트: 깨우기(Wake-on-LAN)용 PC MAC 주소 (주소 → "AA:BB:..,..")</summary>
    public Dictionary<string, string> HostMacs { get; set; } = new();
    /// <summary>실험실 기능 켜기/끄기 (키: lab.&lt;이름&gt;, 기본 꺼짐). 바꿀 때는 통째로 새 사전으로 (다른 스레드가 읽는 중이어도 안전)</summary>
    public Dictionary<string, bool> Labs { get; set; } = new();
    /// <summary>PIN 없이 바로 연결 (위험 · 기본 꺼짐). 켜도 같은 망(사설 IP · Tailscale)에서 온 연결만 PIN 을 건너뜀</summary>
    public bool NoPin { get; set; }
    /// <summary>UPnP: 공유기에 포트를 자동으로 열어 인터넷에서 접속 (기본 꺼짐). UpnpPort 0 = 같은 번호</summary>
    public bool Upnp { get; set; }
    public int UpnpPort { get; set; }
    /// <summary>P2P 직접 연결 (기본 꺼짐) · 연결 코드 (방.키, 비밀)</summary>
    public bool P2p { get; set; }
    /// <summary>처음 설정을 마친 판 (2 = 1.4.0 의 처음 설정: 부팅 · P2P · UPnP · PIN 없이). 낮으면 창을 열 때 한 번 보여 줌</summary>
    public int SetupVersion { get; set; }
    public string P2pCode { get; set; } = "";
    public bool Lab(string key) { var l = Labs; return l != null && l.TryGetValue(key, out var v) && v; }

    /// <summary>설정 폴더. exe 옆에 portable.txt 가 있으면 exe 옆 data 폴더 (포터블)</summary>
    public static string Dir { get => _dir ??= FindDir(); set => _dir = value; }
    static string _dir;
    /// <summary>이름이 바뀌기 전(RemoteNow) 설정 · 페어링 · 인증서를 처음 켤 때 새 폴더로 옮김. 서비스 쪽(ProgramData\RemoteNow)은 그대로 둠</summary>
    static string FindDir()
    {
        var p = PortableDir(); if (p != null) return p;
        return NowKit.TakeOver.Folder(OldDir, NewDir);
    }
    public static string OldDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RemoteNow");
    public static string NewDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FarHand");
    /// <summary>FFmpeg · 웹 화면 자료: 옛 폴더가 있으면 옮기지 않고 그대로 씀 (서비스가 그 안의 ffmpeg.exe 를 경로로 기억하고 있음)</summary>
    public static string LocalDir
    {
        get
        {
            string l = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), old = Path.Combine(l, "RemoteNow"), now = Path.Combine(l, "FarHand");
            return !Directory.Exists(now) && Directory.Exists(old) ? old : now;
        }
    }
    public static bool IsPortable => PortableDir() != null;
    static string PortableDir()
    {
        try { var d = Path.GetDirectoryName(Environment.ProcessPath); return d != null && File.Exists(Path.Combine(d, "portable.txt")) ? Path.Combine(d, "data") : null; }
        catch { return null; }
    }
    static string FilePath => Path.Combine(Dir, "config.json");
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    static readonly object Gate = new();

    public static Config Load()
    {
        Directory.CreateDirectory(Dir);
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath), Opt) ?? new Config(); }
        catch (Exception ex) { Log.Write("설정을 읽지 못해 기본값으로 시작: " + ex.Message); }
        return new Config();
    }

    public void Save()
    {
        lock (Gate)
        {
            Directory.CreateDirectory(Dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Opt));
            File.Move(tmp, FilePath, true);
        }
    }
}

public static class Log
{
    static readonly object Gate = new();
    public static event Action<string> Line;
    public static void Write(string s)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {s}";
        lock (Gate)
        {
            try
            {
                var f = Path.Combine(Config.Dir, Native.IsSystem ? "agent.log" : "host.log");
                if (File.Exists(f) && new FileInfo(f).Length > 2_000_000) File.Move(f, f + ".1", true);
                File.AppendAllText(f, line + Environment.NewLine);
            }
            catch { }
        }
        try { Line?.Invoke(line); } catch { }
    }
}

/// <summary>PIN 페어링 · 토큰. PIN 은 10분 · 한 번만 · 5번 틀리면 1분 잠금 후 새 PIN</summary>
public sealed class Auth
{
    readonly Config _cfg;
    public string Pin { get; private set; } = "";
    public DateTime PinExpires { get; private set; }
    int _failures; DateTime _lockedUntil;
    public event Action Changed;

    public Auth(Config cfg) { _cfg = cfg; NewPin(); }

    public void NewPin()
    {
        Pin = Program.TestPin ?? RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        PinExpires = DateTime.Now.AddMinutes(10);
        Changed?.Invoke();
    }

    public string CurrentPin { get { if (DateTime.Now > PinExpires) NewPin(); return Pin; } }

    static string Hash(string t) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(t)));

    /// <summary>같은 망: 루프백 · 사설 IPv4 · 링크 로컬 · Tailscale(100.64/10) · IPv6 ULA · 링크 로컬. PIN 없이 연결은 여기서 온 것만</summary>
    public static bool IsLocal(IPAddress ip)
    {
        if (ip == null) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;
        var b = ip.GetAddressBytes();
        if (b.Length == 4) return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127);
        return (b[0] & 0xFE) == 0xFC || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80);
    }

    /// <summary>PIN 없이 연결할 수 있는 요청인지 (설정이 켜져 있고 같은 망)</summary>
    public bool NoPinFor(IPAddress remote) => _cfg.NoPin && IsLocal(remote);

    public (string token, string error) Pair(string pin, string name, IPAddress remote = null)
    {
        if (NoPinFor(remote))
        {
            var t0 = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var d0 = new PairedDevice { Id = Guid.NewGuid().ToString("N")[..10], Name = Clean(name), TokenHash = Hash(t0), Paired = DateTime.Now, LastSeen = DateTime.Now };
            lock (_cfg.Devices) _cfg.Devices.Add(d0);
            _cfg.Save();
            Log.Write($"PIN 없이 페어링: {d0.Name} ({remote})");
            Changed?.Invoke();
            return (t0, null);
        }
        if (DateTime.Now < _lockedUntil) return (null, "locked");
        if (DateTime.Now > PinExpires) { NewPin(); return (null, "expired"); }
        if (!CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(pin ?? ""), System.Text.Encoding.UTF8.GetBytes(Pin)))
        {
            if (++_failures >= 5) { _failures = 0; _lockedUntil = DateTime.Now.AddMinutes(1); NewPin(); }
            Log.Write($"PIN 틀림: {Clean(name)}");
            return (null, "wrong");
        }
        _failures = 0;
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var d = new PairedDevice { Id = Guid.NewGuid().ToString("N")[..10], Name = Clean(name), TokenHash = Hash(token), Paired = DateTime.Now, LastSeen = DateTime.Now };
        lock (_cfg.Devices) _cfg.Devices.Add(d);
        _cfg.Save();
        NewPin();
        Log.Write("페어링: " + d.Name);
        return (token, null);
    }

    public PairedDevice Check(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 200) return null;
        var h = System.Text.Encoding.ASCII.GetBytes(Hash(token));
        lock (_cfg.Devices)
        {
            var d = _cfg.Devices.FirstOrDefault(x => CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(x.TokenHash ?? ""), h));
            if (d != null && (DateTime.Now - d.LastSeen).TotalMinutes > 5) { d.LastSeen = DateTime.Now; try { _cfg.Save(); } catch { } }
            return d;
        }
    }

    public bool Forget(string id)
    {
        bool ok; lock (_cfg.Devices) ok = _cfg.Devices.RemoveAll(x => x.Id == id) > 0;
        if (ok) { _cfg.Save(); Changed?.Invoke(); }
        return ok;
    }

    static string Clean(string s)
    {
        s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length == 0 ? "기기" : s.Length > 40 ? s[..40] : s;
    }
}

/// <summary>HTTPS 용 자체 서명 인증서 (브라우저의 WebCodecs 는 보안 연결에서만 동작). 처음 한 번 만들어 config 폴더에 둔다</summary>
public static class Cert
{
    static string PfxPath => Path.Combine(Config.Dir, "remotenow.pfx");
    static string KeyPath => Path.Combine(Config.Dir, "remotenow.key");

    public static X509Certificate2 LoadOrCreate()
    {
        try
        {
            if (File.Exists(PfxPath) && File.Exists(KeyPath))
            {
                var pass = File.ReadAllText(KeyPath).Trim();
                var c = X509CertificateLoader.LoadPkcs12FromFile(PfxPath, pass, X509KeyStorageFlags.Exportable);
                if (c.NotAfter > DateTime.Now.AddDays(30)) return c;
            }
        }
        catch (Exception ex) { Log.Write("인증서를 읽지 못해 새로 만듦: " + ex.Message); }
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest($"CN=RemoteNow {Environment.MachineName}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName(Environment.MachineName); san.AddDnsName("localhost"); san.AddIpAddress(IPAddress.Loopback);
        foreach (var a in NetAddrs.All()) if (IPAddress.TryParse(a.ip, out var ip)) san.AddIpAddress(ip);
        req.CertificateExtensions.Add(san.Build());
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
        var cert = req.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(10));
        var pwd = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
        Directory.CreateDirectory(Config.Dir);
        File.WriteAllBytes(PfxPath, cert.Export(X509ContentType.Pkcs12, pwd));
        File.WriteAllText(KeyPath, pwd);
        Log.Write("HTTPS 인증서를 새로 만듦");
        return X509CertificateLoader.LoadPkcs12FromFile(PfxPath, pwd, X509KeyStorageFlags.Exportable);
    }

    public static string Fingerprint(X509Certificate2 c) => Convert.ToHexString(SHA256.HashData(c.RawData));
}

/// <summary>이 PC 의 접속 주소 (LAN · Tailscale 등)</summary>
public static class NetAddrs
{
    public static List<(string ip, string kind, string name)> All()
    {
        var list = new List<(string, string, string)>();
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    var ip = ua.Address.ToString();
                    if (ip.StartsWith("169.254.")) continue;
                    bool vpn = ip.StartsWith("100.") || ni.Description.Contains("Tailscale", StringComparison.OrdinalIgnoreCase) || ni.Name.Contains("Tailscale", StringComparison.OrdinalIgnoreCase);
                    list.Add((ip, vpn ? "vpn" : "lan", ni.Name));
                }
            }
        }
        catch { }
        return list.OrderBy(x => x.Item2 == "vpn" ? 1 : 0).ToList();
    }

    /// <summary>깨우기(Wake-on-LAN)용: LAN 주소가 있는 실제 유선 · 무선 어댑터의 MAC (가상 · VPN 어댑터 빼고)</summary>
    public static List<string> Macs()
    {
        var list = new List<string>();
        try
        {
            string[] skip = { "virtual", "hyper-v", "vmware", "virtualbox", "tap-", "tailscale", "wireguard", "vpn", "bluetooth", "loopback", "wsl" };
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is not (System.Net.NetworkInformation.NetworkInterfaceType.Ethernet or System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211 or System.Net.NetworkInformation.NetworkInterfaceType.GigabitEthernet)) continue;
                var d = (ni.Description + " " + ni.Name).ToLowerInvariant();
                if (skip.Any(d.Contains)) continue;
                bool lan = ni.GetIPProperties().UnicastAddresses.Any(ua => ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                    && !ua.Address.ToString().StartsWith("169.254.") && !ua.Address.ToString().StartsWith("100."));
                var b = ni.GetPhysicalAddress().GetAddressBytes();
                if (!lan || b.Length != 6 || b.All(x => x == 0)) continue;
                var mac = string.Join(":", b.Select(x => x.ToString("X2")));
                if (!list.Contains(mac)) list.Add(mac);
            }
        }
        catch { }
        return list;
    }
}
