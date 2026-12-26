using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace RemoteNow;

/// <summary>
/// 화면 → H.264 스트림. FFmpeg ddagrab(데스크톱 복제)로 잡고 하드웨어 인코더로 압축, AUD 단위로 잘라 WebSocket 한 메시지 = 프레임 하나.
/// 인코더 옵션 · AUD 자르기는 DeckNow 에서 가져왔다. 서비스 모드(SYSTEM)에서는 입력 데스크톱(Default ↔ Winlogon)이 바뀌면
/// FFmpeg 를 그 데스크톱에서 다시 띄워 UAC · 잠금 화면까지 보인다.
/// </summary>
public sealed class Streamer
{
    readonly Config _cfg;
    public Streamer(Config cfg) { _cfg = cfg; }

    public string Ffmpeg
    {
        get
        {
            if (Native.IsSystem) return Guarded(_cfg.FfmpegPath, Program.ServiceDir);
            if (!string.IsNullOrEmpty(_cfg.FfmpegPath) && File.Exists(_cfg.FfmpegPath)) return _cfg.FfmpegPath;
            var dirs = new List<string> { AppContext.BaseDirectory, Path.Combine(AppContext.BaseDirectory, "ffmpeg"), FfmpegDownloader.InstallDir };
            dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
            var prof = Native.IsSystem ? Program.OwnerProfile : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(prof))
            {
                dirs.Add(Path.Combine(prof, "scoop", "apps", "ffmpeg-shared", "current", "bin"));
                dirs.Add(Path.Combine(prof, "scoop", "apps", "ffmpeg", "current", "bin"));
                foreach (var n in new[] { "Rewynd", "ReNow", "FarHand", "RemoteNow" }) dirs.Add(Path.Combine(prof, "AppData", "Local", n, "ffmpeg"));   // 새 이름 먼저, 옛 이름의 폴더도
            }
            foreach (var d in dirs)
                try { var p = Path.Combine(d.Trim(), "ffmpeg.exe"); if (d.Trim().Length > 0 && File.Exists(p)) return p; } catch { }
            return null;
        }
    }
    /// <summary>SYSTEM 으로 돌 때: 관리자만 쓸 수 있는 서비스 폴더의 사본만 (등록할 때 넣어 둠)</summary>
    public static string Guarded(string path, string serviceDir) =>
        !string.IsNullOrEmpty(path) && Path.GetFullPath(path).StartsWith(Path.Combine(serviceDir, "bin") + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;

    List<string> _available;
    /// <summary>실제로 돌아가는 H.264 인코더 (하드웨어 먼저, 마지막은 항상 libx264)</summary>
    public List<string> Available
    {
        get
        {
            if (_available != null) return _available;
            lock (this)
            {
                if (_available != null) return _available;
                var list = new List<string>();
                var ff = Ffmpeg;
                if (ff != null)
                {
                    foreach (var enc in new[] { "h264_amf", "h264_nvenc", "h264_qsv" })
                    {
                        try
                        {
                            var psi = new ProcessStartInfo(ff, $"-hide_banner -nostdin -loglevel error -f lavfi -i color=black:s=640x360:r=30 -frames:v 3 -c:v {enc} -f null -")
                            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
                            using var p = Process.Start(psi);
                            _ = p.StandardError.ReadToEndAsync();   // 드라이버가 멈춰 끝나지 않는 인코더가 있어도 화면이 영영 안 나오지 않게
                            if (p.WaitForExit(8000)) { if (p.ExitCode == 0) list.Add(enc); } else { Log.Write("인코더 시험이 끝나지 않아 넘어감: " + enc); p.Kill(); }
                        }
                        catch { }
                    }
                    list.Add("libx264");
                }
                return _available = list;
            }
        }
    }
    public void ResetEncoders() { _available = null; }

    /// <summary>창에 보여 줄 것: 아직 알아보는 중이면 기다리지 않음 (예전에는 켤 때 창이 인코더 시험이 끝날 때까지 뜨지 않았다)</summary>
    public string Known => _available == null ? "…" : Encoder;
    public string Encoder
    {
        get
        {
            var a = Available;
            if (a.Count == 0) return "libx264";
            return a.Contains(_cfg.Encoder) ? _cfg.Encoder : a[0];
        }
    }

    public static readonly Dictionary<string, (int w, int fps, int kbps)> Presets = new()
    {
        ["low"] = (1280, 30, 3000),
        ["mid"] = (1600, 60, 8000),
        ["high"] = (1920, 60, 14000),
        ["max"] = (3840, 60, 30000),
        ["pip"] = (640, 12, 900),     // 두 화면: 작게 같이 보는 모니터
    };

    internal string Args(string source, string enc, int w, int h, int fps, int kbps, bool scale)
    {
        int g = Math.Max(1, fps);   // 1초마다 키프레임 → 새로 붙는 화면 · 깨짐 회복이 빠르다
        string rate = $"-b:v {kbps}k -maxrate {kbps * 3 / 2}k -bufsize {kbps / 2}k";
        string encArgs = enc switch
        {
            "h264_amf" => $"-c:v h264_amf -usage ultralowlatency -quality speed -latency 1 -rc vbr_peak {rate} -bf 0 -g {g} -async_depth 1 -aud 1 -header_spacing {g} -forced_idr 1",
            "h264_nvenc" => $"-c:v h264_nvenc -preset p1 -tune ull -zerolatency 1 -rc vbr {rate} -bf 0 -g {g} -forced-idr 1 -bsf:v h264_metadata=aud=insert",
            "h264_qsv" => $"-c:v h264_qsv -preset veryfast -low_delay_brc 1 {rate} -bf 0 -g {g} -bsf:v h264_metadata=aud=insert",
            _ => $"-c:v libx264 -preset ultrafast -tune zerolatency {rate} -bf 0 -g {g} -pix_fmt yuv420p -bsf:v h264_metadata=aud=insert"
        };
        encArgs += " -force_key_frames \"expr:gte(t,n_forced*1)\"";
        string fmt = enc == "libx264" ? "format=yuv420p" : "format=nv12";
        string sc = scale ? $"scale={w}:{h}:flags=bilinear," : "";
        return $"-hide_banner -nostdin -loglevel error -filter_complex \"{source},{sc}{fmt}[v]\" -map \"[v]\" {encArgs} -flush_packets 1 -f h264 pipe:1";
    }

    /// <summary>개발 시험용 화면(--test-screen)이 아니라 진짜 화면을 보내는지</summary>
    public bool HasRealScreen => Program.TestScreen == null;
    static string TestInput(int mon) => $"-re -stream_loop -1 -i \"{Program.TestScreen.Replace("{mon}", mon.ToString())}\" ";

    /// <summary>지켜보기: 모니터의 한 부분을 1초에 두 번, 작은 흑백 그림으로 (커서는 빼고)</summary>
    internal string WatchArgs(Watcher.Job j, bool gdi)
    {
        var r = Screens.Rect(j.Mon);
        int x = (int)(j.X * r.Width), y = (int)(j.Y * r.Height), w = Math.Max(16, (int)(j.W * r.Width)) & ~1, h = Math.Max(16, (int)(j.H * r.Height)) & ~1;
        x = Math.Clamp(x, 0, Math.Max(0, r.Width - w)); y = Math.Clamp(y, 0, Math.Max(0, r.Height - h));
        const string head = "-hide_banner -nostdin -loglevel error ";
        string small = $"scale={WatchJudge.W}:{WatchJudge.H}:flags=area,format=gray[v]\" -map \"[v]\" -flush_packets 1 -f rawvideo pipe:1";
        if (!HasRealScreen) return head + TestInput(j.Mon) + $"-filter_complex \"[0:v]scale={r.Width}:{r.Height},fps=2,crop={w}:{h}:{x}:{y}," + small;
        if (gdi) return head + $"-f gdigrab -framerate 2 -draw_mouse 0 -offset_x {r.X + x} -offset_y {r.Y + y} -video_size {w}x{h} -i desktop -filter_complex \"[0:v]" + small;
        return head + $"-filter_complex \"ddagrab=output_idx={j.Mon}:framerate=2:draw_mouse=0:dup_frames=1:offset_x={x}:offset_y={y}:video_size={w}x{h},hwdownload,format=bgra," + small;
    }

    // ── 같은 설정을 보는 사람끼리 FFmpeg 하나를 나눠 쓴다 ──
    readonly Dictionary<string, Capture> _caps = new();
    public int Viewers { get { lock (_caps) return _caps.Values.Sum(c => c.Count); } }
    public event Action ViewersChanged;

    /// <summary>보는 사람 하나에게 보낸 것 (연결 살펴보기). 물을 때마다 그때까지의 값을 주고 새로 센다</summary>
    public sealed class ViewerStat
    {
        public string Sid, DeviceId; public Func<(int made, int fps, bool gdi)> Source;
        int _frames, _dropped, _depth; long _bytes, _ticks, _since = Stopwatch.GetTimestamp();
        public void Sent(int bytes, long ticks, int waiting) { lock (this) { _frames++; _bytes += bytes; _ticks += ticks; if (waiting > _depth) _depth = waiting; } }
        public void Drop() { lock (this) _dropped++; }
        public object Take(int cpu, string encoder, bool idleSkip)
        {
            lock (this)
            {
                double s = Math.Max(0.001, Stopwatch.GetElapsedTime(_since).TotalSeconds); var src = Source();
                var r = new { t = "health", secs = Math.Round(s, 1), made = Math.Round(src.made / s, 1), want = src.fps, gdi = src.gdi, sent = Math.Round(_frames / s, 1), kbps = (int)(_bytes * 8 / 1000 / s), sendMs = _frames == 0 ? 0 : Math.Round(_ticks * 1000.0 / Stopwatch.Frequency / _frames, 1), waiting = _depth, dropped = _dropped, cpu, encoder, idleSkip };
                _frames = _dropped = _depth = 0; _bytes = _ticks = 0; _since = Stopwatch.GetTimestamp();
                return r;
            }
        }
    }
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, ViewerStat> _stats = new();
    /// <summary>이 기기가 보고 있는 화면의 상태만 준다</summary>
    public ViewerStat Stat(string sid, string deviceId) => sid != null && _stats.TryGetValue(sid, out var v) && v.DeviceId == deviceId ? v : null;
    public bool IdleSkip => _cfg.Lab("lab.idleFrames");

    public async Task Serve(WebSocket ws, int mon, string quality, string sid, string deviceId, CancellationToken ct)
    {
        if (Ffmpeg == null)
        {
            await Send(ws, new { t = "error", error = "ffmpeg" }, ct);
            await ws.CloseAsync(WebSocketCloseStatus.InternalServerError, "ffmpeg not found", ct);
            return;
        }
        var mons = Screens.List();
        if (mon < 0 || mon >= mons.Count) mon = Math.Max(0, mons.FindIndex(m => m.Primary));
        var r = mons.Count > 0 ? mons[mon].Rect : new System.Drawing.Rectangle(0, 0, 1920, 1080);
        (int w, int fps, int kbps) p = Presets.TryGetValue(quality ?? "", out var pp) ? pp : (Math.Min(_cfg.MaxWidth, 3840), _cfg.Fps, _cfg.Kbps);
        int w = Math.Min(p.w, r.Width) & ~1;
        int h = (int)Math.Round((double)r.Height * w / r.Width) & ~1;
        string key = $"{mon}|{r.Width}x{r.Height}|{w}|{p.fps}|{p.kbps}";
        Capture cap;
        lock (_caps)
        {
            if (!_caps.TryGetValue(key, out cap)) _caps[key] = cap = new Capture(this, mon, r.Width, r.Height, w, h, p.fps, p.kbps);
        }
        var stat = new ViewerStat { Sid = sid, DeviceId = deviceId };
        int madeAt = cap.Made;
        stat.Source = () => { int now = cap.Made, n = now - madeAt; madeAt = now; return (n, p.fps, cap.Gdi); };
        var ch = new FrameQueue(Math.Max(8, p.fps * 2 / 5), stat.Drop);
        _stats[sid] = stat;
        // 모니터를 빼거나 해상도 · 방향이 바뀌면 이 연결을 끝냄 → 기기가 바로 다시 붙으면서 새 목록과 크기를 받음 (예전에는 늘어난 그림에 엇나간 자리를 누르게 됨)
        string shape = string.Join(" ", mons.Select(m => m.Rect));
        using var moved = CancellationTokenSource.CreateLinkedTokenSource(ct); ct = moved.Token;
        using var look = new System.Threading.Timer(_ => { try { var now = Screens.List(); if (now.Count > 0 && string.Join(" ", now.Select(m => m.Rect)) != shape) moved.Cancel(); } catch { } }, null, 1000, 1000);
        await Send(ws, new
        {
            t = "info", w, h, mon, fps = p.fps, kbps = p.kbps, encoder = Encoder, sid,
            monitors = mons.Select((m, i) => new { i, name = $"{i + 1}", w = m.Rect.Width, h = m.Rect.Height, primary = m.Primary })
        }, ct);
        cap.Add(ch);
        ViewersChanged?.Invoke();
        try
        {
            var sendDesk = cap.Desktop;
            await Send(ws, new { t = "desk", name = sendDesk }, ct);
            while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                var frame = await ch.Read(ct);
                if (frame.Length == 0)
                {
                    await Send(ws, new { t = "desk", name = cap.Desktop }, ct);
                    continue;
                }
                long t0 = Stopwatch.GetTimestamp();
                await ws.SendAsync(frame, WebSocketMessageType.Binary, true, ct);
                stat.Sent(frame.Length, Stopwatch.GetTimestamp() - t0, ch.Count);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        catch (ChannelClosedException) { }
        finally
        {
            _stats.TryRemove(sid, out _);
            bool empty = cap.Remove(ch);
            if (empty) lock (_caps) { if (cap.Count == 0) { _caps.Remove(key); cap.Stop(); } }
            ViewersChanged?.Invoke();
        }
    }

    static Task Send(WebSocket ws, object o, CancellationToken ct) => ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(o), WebSocketMessageType.Text, true, ct);

    /// <summary>FFmpeg 하나 (모니터 · 크기 · fps · 비트레이트 조합)</summary>
    sealed class Capture
    {
        readonly Streamer _s; readonly int _mon, _mw, _mh, _w, _h, _fps, _kbps;
        readonly List<FrameQueue> _viewers = new();
        readonly List<byte[]> _gop = new();     // 마지막 키프레임부터의 프레임 → 새 시청자가 바로 화면을 본다
        readonly CancellationTokenSource _cts = new();
        public string Desktop = "Default";
        int _fails; bool _useGdi; int _made;
        /// <summary>지금까지 인코더가 낸 프레임 수</summary>
        public int Made => Volatile.Read(ref _made);
        public bool Gdi => _useGdi;

        public Capture(Streamer s, int mon, int mw, int mh, int w, int h, int fps, int kbps)
        {
            _s = s; _mon = mon; _mw = mw; _mh = mh; _w = w; _h = h; _fps = fps; _kbps = kbps;
            new Thread(Run) { IsBackground = true, Name = "capture" }.Start();
        }

        public int Count { get { lock (_viewers) return _viewers.Count; } }
        public void Add(FrameQueue q) { lock (_viewers) { q.Fill(_gop); _viewers.Add(q); } }
        public bool Remove(FrameQueue q) { lock (_viewers) { _viewers.Remove(q); return _viewers.Count == 0; } }
        public void Stop() { _cts.Cancel(); }

        void Broadcast(byte[] au, bool key)
        {
            Interlocked.Increment(ref _made);
            lock (_viewers)
            {
                if (key) _gop.Clear();
                if (_gop.Count < 240) _gop.Add(au);
                foreach (var v in _viewers) v.Push(au, key);
            }
        }

        void Run()
        {
            var ct = _cts.Token;
            while (!ct.IsCancellationRequested)
            {
                string desk = Native.IsSystem ? Native.InputDesktop() : "Default";
                if (desk != Desktop)
                {
                    Desktop = desk;
                    lock (_viewers) { _gop.Clear(); foreach (var v in _viewers) v.Reset(); }
                }
                var enc = _s.Encoder;
                bool scale = _w != _mw || _h != _mh;
                string src = _useGdi
                    ? $"gdigrab" // 아래 Args 에서 쓰지 않음 (입력 장치라서 따로)
                    : $"ddagrab=output_idx={_mon}:framerate={_fps}:draw_mouse=1:dup_frames={(_s._cfg.Lab("lab.idleFrames") ? 0 : 1)},hwdownload,format=bgra";   // 실험실: 화면이 그대로면 프레임을 보내지 않음
                string args = !_s.HasRealScreen ? TestArgs(enc) : _useGdi ? GdiArgs(enc, scale) : _s.Args(src, enc, _w, _h, _fps, _kbps, scale);
                Native.Child p = null;
                var started = DateTime.Now;
                try
                {
                    p = Native.Start(_s.Ffmpeg, args, Native.IsSystem ? "winsta0\\" + desk : null);
                    var err = new StringBuilder();
                    var errTask = Task.Run(() => { try { using var r = new StreamReader(p.StdErr); string l; while ((l = r.ReadLine()) != null) lock (err) if (err.Length < 4000) err.AppendLine(l); } catch { } });
                    // 서비스 모드: 데스크톱이 바뀌면 FFmpeg 를 끊고 새 데스크톱에서 다시
                    using var watch = Native.IsSystem ? new System.Threading.Timer(_ => { if (Native.InputDesktop() != desk) p.Kill(); }, null, 250, 250) : null;
                    using var reg = ct.Register(() => p.Kill());
                    Pump(p.StdOut, ct);
                    errTask.Wait(1000);
                    if (!ct.IsCancellationRequested && (DateTime.Now - started).TotalSeconds < 3 && Native.InputDesktop() == desk)
                    {
                        _fails++;
                        Log.Write($"화면 캡처가 바로 끝남 ({(_useGdi ? "gdigrab" : "ddagrab")}, {desk}): {err.ToString().Trim()}");
                        if (_fails >= 2 && !_useGdi) { _useGdi = true; _fails = 0; Log.Write("gdigrab 으로 바꿔 시도"); }
                    }
                    else _fails = 0;
                }
                catch (Exception ex) { Log.Write("FFmpeg 시작 실패: " + ex.Message); _fails++; }
                finally { p?.Dispose(); }
                if (!ct.IsCancellationRequested) Thread.Sleep(Math.Min(3000, 150 * (1 + _fails * _fails)));
            }
        }

        string GdiArgs(string enc, bool scale)
        {
            var r = Screens.Rect(_mon);
            var a = _s.Args("[0:v]format=bgra", enc, _w, _h, _fps, _kbps, scale);
            return a.Replace("-hide_banner -nostdin -loglevel error ", $"-hide_banner -nostdin -loglevel error -f gdigrab -framerate {_fps} -draw_mouse 1 -offset_x {r.X} -offset_y {r.Y} -video_size {r.Width}x{r.Height} -i desktop ");
        }

        string TestArgs(string enc) => _s.Args($"[0:v]fps={_fps},format=bgra", enc, _w, _h, _fps, _kbps, true).Replace("-hide_banner -nostdin -loglevel error ", "-hide_banner -nostdin -loglevel error " + TestInput(_mon));

        void Pump(Stream s, CancellationToken ct)
        {
            var buf = new byte[4 << 20];
            int len = 0;
            while (!ct.IsCancellationRequested)
            {
                if (len == buf.Length) { Array.Resize(ref buf, buf.Length * 2); }
                int n;
                try { n = s.Read(buf, len, buf.Length - len); } catch { break; }
                if (n <= 0) break;
                int scanFrom = Math.Max(0, len - 4);
                len += n;
                int start = FindAud(buf, 0, len);
                if (start < 0) continue;
                while (true)
                {
                    int next = FindAud(buf, Math.Max(start + 4, scanFrom), len);
                    if (next < 0) break;
                    if (HasSlice(buf, start, next, out bool key)) Broadcast(buf[start..next], key);
                    start = next;
                }
                if (start > 0) { Buffer.BlockCopy(buf, start, buf, 0, len - start); len -= start; }
            }
        }
    }

    /// <summary>start 이후 첫 AUD NAL 의 시작 코드 위치</summary>
    static int FindAud(byte[] d, int from, int len)
    {
        for (int i = Math.Max(0, from); i + 4 < len; i++)
        {
            if (d[i] == 0 && d[i + 1] == 0)
            {
                if (d[i + 2] == 1 && (d[i + 3] & 0x1F) == 9) return i > 0 && d[i - 1] == 0 ? i - 1 : i;
                if (d[i + 2] == 0 && d[i + 3] == 1 && (d[i + 4] & 0x1F) == 9) return i;
            }
        }
        return -1;
    }

    /// <summary>AUD 만 있는 빈 유닛은 보내지 않는다. IDR(5) · SPS(7) 가 있으면 키프레임</summary>
    static bool HasSlice(byte[] d, int s, int e, out bool key)
    {
        key = false; bool slice = false;
        for (int i = s; i + 3 < e; i++)
            if (d[i] == 0 && d[i + 1] == 0 && d[i + 2] == 1)
            {
                int t = d[i + 3] & 0x1F;
                if (t == 5 || t == 7) key = true;
                if (t is >= 1 and <= 5) slice = true;
            }
        return slice;
    }
}

/// <summary>
/// 보는 사람 하나에게 보낼 프레임. 줄이 느려 밀리면 쌓아 두지 않고 비운 뒤 다음 키프레임부터 다시 보낸다.
/// (예전에는 90장까지 쌓여 1.5초 늦은 화면을 계속 보았고, 중간 프레임이 빠진 채로 보내 다음 키프레임까지 그림이 깨졌다)
/// </summary>
public sealed class FrameQueue
{
    readonly Queue<byte[]> _q = new(); readonly SemaphoreSlim _any = new(0); readonly int _max; readonly Action _drop; bool _wait;
    public FrameQueue(int max, Action drop) { _max = max; _drop = drop; }
    public int Count { get { lock (_q) return _q.Count; } }
    void Add(byte[] f) { _q.Enqueue(f); _any.Release(); }
    void Clear() { for (int n = _q.Count(f => f.Length > 0); n > 0; n--) _drop?.Invoke(); _q.Clear(); }
    /// <summary>새로 붙은 사람: 마지막 키프레임부터 한꺼번에</summary>
    public void Fill(List<byte[]> gop) { lock (_q) { foreach (var f in gop) Add(f); _wait = gop.Count == 0; } }
    public void Push(byte[] f, bool key)
    {
        lock (_q)
        {
            if (_wait && !key) { _drop?.Invoke(); return; }
            if (key) { _wait = false; if (_q.Count > _max / 4) Clear(); }        // 새 키프레임이 왔으니 밀린 것은 필요 없음
            else if (_q.Count >= _max) { Clear(); _wait = true; _drop?.Invoke(); return; }
            Add(f);
        }
    }
    /// <summary>데스크톱이 바뀜 (빈 프레임으로 알림)</summary>
    public void Reset() { lock (_q) { Clear(); _wait = true; Add(Array.Empty<byte>()); } }
    public async Task<byte[]> Read(CancellationToken ct)
    {
        while (true) { await _any.WaitAsync(ct); lock (_q) if (_q.Count > 0) return _q.Dequeue(); }   // 비워진 만큼은 헛돌고 넘어감
    }
}

/// <summary>FFmpeg 가 없으면 받아 온다 (BtbN 빌드, ReNow 와 같은 곳). 서비스 모드에서는 ProgramData 에 둔다</summary>
public static class FfmpegDownloader
{
    public const string Url = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip";
    public static string InstallDir => Path.Combine(Config.LocalDir, "ffmpeg");

    public static async Task<string> DownloadAsync(IProgress<int> progress, string dir = null)
    {
        dir ??= InstallDir;
        Directory.CreateDirectory(dir);
        string zip = Path.Combine(Path.GetTempPath(), "remotenow_ffmpeg.zip");
        using (var http = new HttpClient())
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("FarHand");
            using var resp = await http.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? 0, got = 0;
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(zip);
            var b = new byte[1 << 16]; int n;
            while ((n = await src.ReadAsync(b)) > 0) { await dst.WriteAsync(b.AsMemory(0, n)); got += n; if (total > 0) progress?.Report((int)(got * 100 / total)); }
        }
        return await Task.Run(() =>
        {
            string exe = null;
            using (var z = System.IO.Compression.ZipFile.OpenRead(zip))
                foreach (var e in z.Entries.Where(x => x.FullName.Replace('\\', '/').Contains("/bin/") && x.Name.Length > 0 && !x.Name.StartsWith("ffplay") && !x.Name.StartsWith("ffprobe")))
                {
                    var d = Path.Combine(dir, e.Name);
                    System.IO.Compression.ZipFileExtensions.ExtractToFile(e, d, true);
                    if (e.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase)) exe = d;
                }
            try { File.Delete(zip); } catch { }
            return exe ?? throw new IOException("압축 파일에서 ffmpeg.exe 를 찾지 못함");
        });
    }
}
