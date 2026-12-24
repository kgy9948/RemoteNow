using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace RemoteNow;

/// <summary>지금 붙어 있는 기기 (화면 · 입력 연결 단위)</summary>
public sealed class Session
{
    public string Id = Guid.NewGuid().ToString("N")[..8];
    public string Device, Ip, Kind;
    public DateTime Since = DateTime.Now;
    public bool Kicked;   // PC 쪽에서 끊음 (실험실 '연결이 끝나면 잠그기' 에서 뺌)
    public CancellationTokenSource Cts = new();
}

/// <summary>
/// HTTPS 서버 (Kestrel): 웹 클라이언트 파일 · 페어링 · WebSocket(화면 · 입력 · 소리) · 파일 받기.
/// 모든 WebSocket 은 첫 메시지로 토큰을 보내야 한다 (주소창 · 로그에 토큰이 남지 않게).
/// </summary>
public sealed class Server
{
    readonly Config _cfg; readonly Auth _auth; readonly Streamer _stream; readonly AudioOut _audio = new();
    WebApplication _app;
    public System.Security.Cryptography.X509Certificates.X509Certificate2 Cert { get; private set; }
    public string Fingerprint => Cert == null ? "" : RemoteNow.Cert.Fingerprint(Cert);
    public readonly ConcurrentDictionary<string, Session> Sessions = new();
    public event Action SessionsChanged;
    public string Error { get; private set; }

    public Server(Config cfg, Auth auth, Streamer stream) { _cfg = cfg; _auth = auth; _stream = stream; }

    public async Task StartAsync()
    {
        Cert = RemoteNow.Cert.LoadOrCreate();
        var b = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = Config.Dir });
        b.Logging.ClearProviders();
        b.WebHost.ConfigureKestrel(k =>
        {
            k.Limits.MaxRequestBodySize = null;
            k.Listen(Program.Loopback ? IPAddress.Loopback : IPAddress.Any, _cfg.Port, l => l.UseHttps(Cert));
        });
        _app = b.Build();
        _app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });
        _app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            ctx.Response.Headers["Cache-Control"] = "no-store";
            await next();
        });
        _app.MapGet("/api/hello", (HttpContext ctx) => Results.Json(new { app = "RemoteNow" /* 옛 이름 그대로: 옛 버전 앱이 이 이름으로 찾음 */, name = _cfg.HostName, version = Program.Version, fp = Fingerprint, nopin = _auth.NoPinFor(ctx.Connection.RemoteIpAddress) }));
        _app.MapPost("/api/pair", async (HttpContext ctx) =>
        {
            JsonNode n; try { n = await JsonNode.ParseAsync(ctx.Request.Body); } catch { return Results.BadRequest(); }
            var (token, err) = _auth.Pair((string)n?["pin"], (string)n?["name"], ctx.Connection.RemoteIpAddress);
            return token == null ? Results.Json(new { error = err }, statusCode: 403) : Results.Json(new { token, name = _cfg.HostName });
        });
        _app.MapPost("/api/upload", (Delegate)Upload);
        _app.MapGet("/api/download/{id}/{name}", (string id, string name) => Download(id));
        _app.Map("/ws", Ws);
        _app.MapGet("/{**path}", (string path) => Static(path));
        await _app.StartAsync();
        Log.Write($"서버 시작: https://*:{_cfg.Port}");
    }

    public async Task StopAsync() { _stopping = true; try { if (_app != null) await _app.StopAsync(); } catch { } }
    volatile bool _stopping;

    // ── 웹 클라이언트 파일 (exe 에 들어 있음) ──
    static readonly Dictionary<string, string> Types = new()
    {
        [".html"] = "text/html; charset=utf-8", [".js"] = "text/javascript; charset=utf-8", [".css"] = "text/css; charset=utf-8",
        [".svg"] = "image/svg+xml", [".png"] = "image/png", [".json"] = "application/json", [".webmanifest"] = "application/manifest+json", [".ico"] = "image/x-icon"
    };
    static IResult Static(string path)
    {
        path = string.IsNullOrEmpty(path) ? "index.html" : path.Replace('\\', '/');
        if (path.Contains("..")) return Results.NotFound();
        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("www/" + path);
        if (s == null) return Results.NotFound();
        return Results.Stream(s, Types.GetValueOrDefault(Path.GetExtension(path).ToLowerInvariant(), "application/octet-stream"));
    }

    PairedDevice Bearer(HttpContext ctx)
    {
        var h = ctx.Request.Headers.Authorization.ToString();
        return h.StartsWith("Bearer ") ? _auth.Check(h[7..].Trim()) : null;
    }

    /// <summary>기기 → PC 파일 보내기: 받은 파일 폴더(기본: 다운로드\RemoteNow)에 저장</summary>
    async Task<IResult> Upload(HttpContext ctx)
    {
        var dev = Bearer(ctx);
        if (dev == null) return Results.Unauthorized();
        string name = Path.GetFileName(ctx.Request.Query["name"].ToString());
        name = string.Concat(name.Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim();
        if (name.Length == 0) name = "file";
        var dir = Program.DownloadDir(_cfg);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name);
        for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
        try
        {
            await using (var f = File.Create(path)) await ctx.Request.Body.CopyToAsync(f, ctx.RequestAborted);
            Log.Write($"파일 받음: {Path.GetFileName(path)} ({dev.Name})");
            FileReceived?.Invoke(path, dev.Name);
            return Results.Json(new { ok = true, name = Path.GetFileName(path) });
        }
        catch (Exception ex) { try { File.Delete(path); } catch { } return Results.Json(new { error = ex.Message }, statusCode: 500); }
    }
    public event Action<string, string> FileReceived;

    // ── PC → 기기 파일 받기: PC 에서 복사(Ctrl+C)한 파일을 기기가 받는다. 목록을 줄 때 파일마다 추측할 수 없는 일회성 주소(10분)를 만든다 ──
    readonly ConcurrentDictionary<string, (string path, DateTime exp)> _downloads = new();
    object Offer(string device)
    {
        foreach (var kv in _downloads) if (kv.Value.exp < DateTime.Now) _downloads.TryRemove(kv.Key, out _);
        var (files, dirs) = Clip.GetFiles();
        var list = new List<object>();
        foreach (var f in files.Take(50))
        {
            try
            {
                var fi = new FileInfo(f);
                var id = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
                _downloads[id] = (fi.FullName, DateTime.Now.AddMinutes(10));
                list.Add(new { url = $"/api/download/{id}/{Uri.EscapeDataString(fi.Name)}", name = fi.Name, size = fi.Length });
            }
            catch { }
        }
        if (list.Count > 0) Log.Write($"파일 내려보내기 준비: {list.Count}개 ({device})");
        return new { t = "files", list, dirs };
    }
    IResult Download(string id)
    {
        if (string.IsNullOrEmpty(id) || !_downloads.TryGetValue(id, out var d) || d.exp < DateTime.Now || !File.Exists(d.path)) return Results.NotFound();
        return Results.File(d.path, "application/octet-stream", Path.GetFileName(d.path), enableRangeProcessing: true);
    }

    // ── WebSocket: 첫 메시지 {"token","kind":"video|input|audio", ...} ──
    async Task Ws(HttpContext ctx)
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
        using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
        JsonNode hello;
        using (var t = new CancellationTokenSource(TimeSpan.FromSeconds(8)))
        {
            try { hello = JsonNode.Parse(await ReadText(ws, t.Token)); } catch { return; }
        }
        var dev = _auth.Check((string)hello?["token"]);
        if (dev == null)
        {
            try { await ws.SendAsync(Encoding.UTF8.GetBytes("{\"t\":\"auth\",\"ok\":false}"), WebSocketMessageType.Text, true, default); await ws.CloseAsync(WebSocketCloseStatus.PolicyViolation, "unauthorized", default); } catch { }
            return;
        }
        string kind = (string)hello["kind"] ?? "input";
        var rip = ctx.Connection.RemoteIpAddress;
        bool viaP2p = rip != null && System.Net.IPAddress.IsLoopback(rip) && ctx.Request.Headers["X-RN-Via"] == "p2p";
        var s = new Session { Device = dev.Name, Ip = viaP2p ? "P2P" : rip?.MapToIPv4().ToString(), Kind = kind };
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(s.Cts.Token, ctx.RequestAborted);
        Sessions[s.Id] = s;
        if (kind == "input") Log.Write($"연결: {dev.Name} ({s.Ip})");
        SessionsChanged?.Invoke();
        try
        {
            await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { t = "auth", ok = true, name = _cfg.HostName, mode = Program.Mode, admin = Native.IsAdmin, system = Native.IsSystem, version = Program.Version, mac = kind == "input" ? NetAddrs.Macs() : null, p2p = kind == "input" && _cfg.P2p ? _cfg.P2pCode : null }), WebSocketMessageType.Text, true, linked.Token);
            if (kind != "input")   // 화면 · 소리는 보내기만 함 → 끊김(닫기 프레임)을 알아채려면 따로 읽어야 한다
                _ = Task.Run(async () =>
                {
                    var b = new byte[512];
                    try { while (true) { var r = await ws.ReceiveAsync(b, linked.Token); if (r.MessageType == WebSocketMessageType.Close) break; } }
                    catch { }
                    finally { try { linked.Cancel(); } catch { } }
                });
            switch (kind)
            {
                case "video": await _stream.Serve(ws, (int?)hello["mon"] ?? -1, (string)hello["q"], linked.Token); break;
                case "audio": await _audio.Serve(ws, linked.Token); break;
                default: await InputLoop(ws, dev.Name, linked.Token); break;
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        catch (Exception ex) { Log.Write($"연결 오류 ({kind}): {ex.Message}"); }
        finally
        {
            Sessions.TryRemove(s.Id, out _);
            if (kind == "input") { Input.Release(); Log.Write($"연결 끝: {dev.Name}"); if (!s.Kicked) MaybeLock(); }
            SessionsChanged?.Invoke();
            try
            {
                if (ws.State == WebSocketState.Open) await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", new CancellationTokenSource(2000).Token);
                else if (ws.State == WebSocketState.CloseReceived) await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", new CancellationTokenSource(2000).Token);
            }
            catch { }
        }
    }

    /// <summary>실험실: 원격 연결이 모두 끝나고 5초 동안 다시 붙지 않으면 PC 를 잠근다 (잠깐 끊겼다 다시 붙는 경우는 그대로)</summary>
    void MaybeLock()
    {
        if (_stopping || !_cfg.Lab("lab.lockOnDisconnect")) return;
        Task.Run(async () =>
        {
            await Task.Delay(5000);
            if (_stopping || !_cfg.Lab("lab.lockOnDisconnect") || Sessions.Values.Any(x => x.Kind == "input")) return;
            Log.Write("실험실: 원격 연결이 모두 끝나 PC 를 잠금");
            Input.LockPc();
        });
    }

    async Task InputLoop(WebSocket ws, string device, CancellationToken ct)
    {
        string lastDesk = null;
        CancellationTokenSource clipWatch = null;
        using var deskTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        var push = Task.Run(async () =>
        {
            try
            {
                while (await deskTimer.WaitForNextTickAsync(ct))
                {
                    var d = Native.InputDesktop();
                    if (d != lastDesk) { lastDesk = d; await SendLocked(ws, new { t = "desk", name = d, secure = Native.IsSecure(d), reachable = Native.IsSystem || !Native.IsSecure(d) }, ct); }
                }
            }
            catch { }
        }, ct);
        while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
        {
            var txt = await ReadText(ws, ct);
            if (txt == null) break;
            JsonNode n; try { n = JsonNode.Parse(txt); } catch { continue; }
            switch ((string)n?["t"])
            {
                case "ping": await SendLocked(ws, new { t = "pong", c = (double?)n["c"] ?? 0 }, ct); break;
                case "clip.set": Clip.Set((string)n["text"] ?? ""); break;
                case "clip.get": await SendLocked(ws, new { t = "clip", text = Clip.Get() ?? "" }, ct); break;
                case "files.get": await SendLocked(ws, Offer(device), ct); break;
                case "clip.watch":   // 실험실: PC 클립보드가 바뀌면 기기로 보냄 (기기가 켰을 때만)
                    clipWatch?.Cancel(); clipWatch = null;
                    if ((bool?)n["on"] == true)
                    {
                        var cw = clipWatch = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        _ = Task.Run(async () =>
                        {
                            string last = Clip.Get();
                            try
                            {
                                while (!cw.IsCancellationRequested)
                                {
                                    await Task.Delay(1500, cw.Token);
                                    var now = Clip.Get();
                                    if (now == null || now == last) continue;
                                    last = now;
                                    if (now.Length > 0 && now.Length <= 100_000) await SendLocked(ws, new { t = "clip", text = now, auto = true }, cw.Token);
                                }
                            }
                            catch { }
                        });
                    }
                    break;
                default: Input.Handle(n); break;
            }
        }
        clipWatch?.Cancel();
    }

    readonly SemaphoreSlim _sendGate = new(1, 1);
    async Task SendLocked(WebSocket ws, object o, CancellationToken ct)
    {
        await _sendGate.WaitAsync(ct);
        try { await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(o), WebSocketMessageType.Text, true, ct); }
        finally { _sendGate.Release(); }
    }

    static async Task<string> ReadText(WebSocket ws, CancellationToken ct)
    {
        var buf = new byte[16 * 1024];
        using var ms = new MemoryStream();
        while (true)
        {
            var r = await ws.ReceiveAsync(buf, ct);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            ms.Write(buf, 0, r.Count);
            if (ms.Length > 1 << 20) return null;
            if (r.EndOfMessage) return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
        }
    }

    public void Kick(string id = null)
    {
        foreach (var s in Sessions.Values) if (id == null || s.Id == id) try { s.Kicked = true; s.Cts.Cancel(); } catch { }
    }
}

/// <summary>클립보드 (STA 스레드 하나, 지금 입력 데스크톱에 붙어서)</summary>
public static class Clip
{
    static readonly System.Collections.Concurrent.BlockingCollection<Action> Q = new();
    static IntPtr _desk;
    static Clip()
    {
        var t = new Thread(() => { foreach (var a in Q.GetConsumingEnumerable()) { try { Native.AttachThreadToInputDesktop(ref _desk); a(); } catch (Exception ex) { Log.Write("클립보드 오류: " + ex.Message); } } }) { IsBackground = true, Name = "clip" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }
    public static void Set(string text) { if (text.Length > 0 && text.Length < 1_000_000) Q.Add(() => System.Windows.Forms.Clipboard.SetText(text)); }
    /// <summary>PC 클립보드에 복사된 파일들 (탐색기에서 Ctrl+C). 폴더는 세기만 한다</summary>
    public static (List<string> files, int dirs) GetFiles()
    {
        (List<string>, int) r = (new List<string>(), 0); using var done = new ManualResetEventSlim();
        Q.Add(() =>
        {
            try
            {
                if (!System.Windows.Forms.Clipboard.ContainsFileDropList()) return;
                var files = new List<string>(); int dirs = 0;
                foreach (var p in System.Windows.Forms.Clipboard.GetFileDropList())
                    if (File.Exists(p)) files.Add(p); else if (Directory.Exists(p)) dirs++;
                r = (files, dirs);
            }
            finally { done.Set(); }
        });
        return done.Wait(3000) ? r : (new List<string>(), 0);
    }
    public static string Get()
    {
        string r = null; using var done = new ManualResetEventSlim();
        Q.Add(() => { try { r = System.Windows.Forms.Clipboard.ContainsText() ? System.Windows.Forms.Clipboard.GetText() : ""; } finally { done.Set(); } });
        done.Wait(3000);
        return r;
    }
}

/// <summary>UDP 48301 으로 "REMOTENOW_DISCOVER" 가 오면 이 PC 정보를 답한다 (앱 · Windows 클라이언트가 LAN 에서 찾음)</summary>
public static class Discovery
{
    public const int Port = 48301;
    static UdpClient _udp;
    public static void Start(Config cfg, Func<string> fp)
    {
        try
        {
            _udp = new UdpClient(new IPEndPoint(IPAddress.Any, Port)) { EnableBroadcast = true };
            Task.Run(async () =>
            {
                while (_udp != null)
                {
                    try
                    {
                        var r = await _udp.ReceiveAsync();
                        if (Encoding.UTF8.GetString(r.Buffer).Trim() != "REMOTENOW_DISCOVER") continue;
                        var reply = JsonSerializer.SerializeToUtf8Bytes(new { app = "RemoteNow" /* 옛 이름 그대로: 옛 버전 앱이 이 이름으로 찾음 */, name = cfg.HostName, port = cfg.Port, fp = fp(), version = Program.Version });
                        await _udp.SendAsync(reply, reply.Length, r.RemoteEndPoint);
                    }
                    catch (ObjectDisposedException) { break; }
                    catch { await Task.Delay(300); }
                }
            });
        }
        catch (Exception ex) { Log.Write($"검색 포트 {Port} 열기 실패: " + ex.Message); }
    }
    public static void Stop() { try { _udp?.Dispose(); } catch { } _udp = null; }

    /// <summary>LAN 에 있는 RemoteNow PC 찾기 (브로드캐스트, 1.2초)</summary>
    public static async Task<List<(string ip, int port, string name, string fp)>> Find()
    {
        var found = new List<(string, int, string, string)>();
        using var u = new UdpClient(0) { EnableBroadcast = true };
        var msg = Encoding.UTF8.GetBytes("REMOTENOW_DISCOVER");
        var targets = new List<IPAddress> { IPAddress.Broadcast };
        foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork && ua.IPv4Mask != null)
                {
                    var a = ua.Address.GetAddressBytes(); var m = ua.IPv4Mask.GetAddressBytes();
                    targets.Add(new IPAddress(a.Select((x, i) => (byte)(x | ~m[i])).ToArray()));
                }
        foreach (var t in targets.Distinct()) try { await u.SendAsync(msg, msg.Length, new IPEndPoint(t, Port)); } catch { }
        var end = DateTime.Now.AddMilliseconds(1200);
        while (DateTime.Now < end)
        {
            var rt = u.ReceiveAsync();
            if (await Task.WhenAny(rt, Task.Delay(end - DateTime.Now)) != rt) break;
            try
            {
                var n = JsonNode.Parse(rt.Result.Buffer);
                if ((string)n?["app"] is not ("RemoteNow" or "FarHand")) continue;
                var ip = rt.Result.RemoteEndPoint.Address.ToString();
                if (!found.Any(f => f.Item1 == ip)) found.Add((ip, (int?)n["port"] ?? 48300, (string)n["name"] ?? ip, (string)n["fp"] ?? ""));
            }
            catch { }
        }
        return found;
    }
}
