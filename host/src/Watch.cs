using System.Diagnostics;
using System.Drawing;
using System.Text;

namespace RemoteNow;

/// <summary>
/// 지켜보기의 판단: 48×27 칸 밝기 그림을 차례로 받아 '바뀜' 또는 '멈춤' 을 알려 준다. 화면 · 시계와 떨어져 있어 시험할 수 있다.
/// </summary>
public sealed class WatchJudge
{
    public const int W = 48, H = 27, Cells = W * H;
    const int Step = 14;                 // 칸 하나가 이만큼 달라져야 바뀐 칸
    readonly bool _stop; readonly double _secs; readonly int _need;
    byte[] _ref; double _moved; int _hits;

    /// <param name="stop">true = 움직임이 secs 초 동안 멈추면, false = 처음과 달라지면</param>
    /// <param name="sense">small · normal · large (얼마나 바뀌어야 하는지)</param>
    public WatchJudge(bool stop, double secs, string sense)
    {
        _stop = stop; _secs = secs;
        _need = sense switch { "small" => 4, "large" => Cells / 8, _ => 20 };
    }

    static int Diff(byte[] a, byte[] b) { int n = 0; for (int i = 0; i < Cells; i++) if (Math.Abs(a[i] - b[i]) > Step) n++; return n; }

    /// <summary>아직이면 null, 조건이 되면 "changed" · "stopped"</summary>
    public string Feed(byte[] gray, double t)
    {
        if (_ref == null) { _ref = (byte[])gray.Clone(); _moved = t; return null; }
        bool differs = Diff(gray, _ref) >= _need;
        if (!_stop)
        {
            _hits = differs ? _hits + 1 : 0;           // 한 번 번쩍한 것은 넘김: 두 번 이어서 다를 때만
            return _hits >= 2 ? "changed" : null;
        }
        // 멈춤: 바로 앞 그림이 아니라 '마지막으로 움직였을 때' 와 견줌 → 아주 천천히 차오르는 진행 막대도 움직임으로 봄
        if (differs) { _ref = (byte[])gray.Clone(); _moved = t; return null; }
        return t - _moved >= _secs ? "stopped" : null;
    }

    /// <summary>잠금 화면 등으로 쉬었다가 다시: 쉰 시간은 '멈춰 있던 시간' 으로 세지 않음</summary>
    public void Resume(double t) { _moved = t; _hits = 0; }
}

/// <summary>
/// 화면의 한 부분을 지켜본다 (기기마다 하나). 그 부분만 1초에 두 번, 48×27 흑백으로 줄여 메모리에서 견주고 버린다: 그림은 어디에도 저장하지 않는다.
/// 기기와 연결이 끊겨도 이어서 지켜보고, 다시 연결하면 결과를 알려 준다. PC 창의 첫 화면에 보이고 거기서 끌 수 있다.
/// </summary>
public sealed class Watcher
{
    public sealed class Job
    {
        public string Id = Guid.NewGuid().ToString("N")[..8], DeviceId, Device, Mode, Sense, State = "watching";   // watching · paused · changed · stopped · ended · error
        public int Mon, Secs; public double X, Y, W, H;
        public DateTime Since = DateTime.Now; public DateTime? At;
        internal CancellationTokenSource Cts = new();
        public bool Live => State is "watching" or "paused";
    }
    public const int MaxJobs = 4, MaxHours = 12;
    readonly Streamer _s;
    readonly Dictionary<string, Job> _jobs = new();   // 기기 → 하나
    /// <summary>상태가 바뀜 (기기 id)</summary>
    public event Action<string> Changed;
    public Watcher(Streamer s) { _s = s; }

    public List<Job> Live { get { lock (_jobs) return _jobs.Values.Where(j => j.Live).ToList(); } }
    public object For(string device)
    {
        lock (_jobs)
        {
            if (!_jobs.TryGetValue(device, out var j)) return new { t = "watch", state = "none" };
            return new { t = "watch", id = j.Id, state = j.State, mode = j.Mode, secs = j.Secs, sense = j.Sense, mon = j.Mon, x = j.X, y = j.Y, w = j.W, h = j.H, ago = (int)(DateTime.Now - j.Since).TotalSeconds, doneAgo = j.At is { } a ? (int)(DateTime.Now - a).TotalSeconds : (int?)null };
        }
    }

    /// <summary>시작. 받지 않았으면 이유</summary>
    public string Start(PairedDevice dev, int mon, double x, double y, double w, double h, string mode, int secs, string sense)
    {
        if (_s.Ffmpeg == null) return "ffmpeg";
        if (!(x >= 0 && y >= 0 && w >= 0.01 && h >= 0.01 && x + w <= 1.0001 && y + h <= 1.0001)) return "area";
        var j = new Job { DeviceId = dev.Id, Device = dev.Name, Mon = mon, X = x, Y = y, W = w, H = h, Mode = mode == "stop" ? "stop" : "change", Secs = Math.Clamp(secs, 3, 600), Sense = sense is "small" or "large" ? sense : "normal" };
        lock (_jobs)
        {
            if (_jobs.TryGetValue(dev.Id, out var old)) old.Cts.Cancel();
            else if (_jobs.Values.Count(o => o.Live) >= MaxJobs) return "many";
            _jobs[dev.Id] = j;
        }
        Log.Write($"지켜보기 시작: {dev.Name} · 모니터 {mon + 1} · {(j.Mode == "stop" ? $"{j.Secs}초 멈추면" : "바뀌면")}");
        new Thread(() => Run(j)) { IsBackground = true, Name = "watch" }.Start();
        Changed?.Invoke(dev.Id);
        return null;
    }

    public void Stop(string device, string why = null)
    {
        Job j; lock (_jobs) { if (!_jobs.Remove(device, out j)) return; }
        j.Cts.Cancel();
        if (j.Live) Log.Write($"지켜보기 끔: {j.Device}{(why == null ? "" : " (" + why + ")")}");
        Changed?.Invoke(device);
    }
    public void StopAll() { List<string> ids; lock (_jobs) ids = _jobs.Keys.ToList(); foreach (var id in ids) Stop(id); }

    void State(Job j, string state)
    {
        lock (_jobs)
        {
            if (j.Cts.IsCancellationRequested || j.State == state) return;
            j.State = state; if (!j.Live) j.At = DateTime.Now;
        }
        if (!j.Live) Log.Write($"지켜보기 결과: {j.Device} · {state}");
        Changed?.Invoke(j.DeviceId);
    }

    void Run(Job j)
    {
        var ct = j.Cts.Token; var clock = Stopwatch.StartNew();
        var judge = new WatchJudge(j.Mode == "stop", j.Secs, j.Sense);
        int fails = 0; bool gdi = false;
        while (!ct.IsCancellationRequested)
        {
            if (clock.Elapsed.TotalHours > MaxHours) { State(j, "ended"); return; }
            // 잠금 화면 · UAC 로 바뀐 것은 이 부분이 바뀐 것이 아니다: 돌아올 때까지 쉼
            if (_s.HasRealScreen && Native.IsSecure(Native.InputDesktop())) { State(j, "paused"); ct.WaitHandle.WaitOne(1000); continue; }
            State(j, "watching");
            judge.Resume(clock.Elapsed.TotalSeconds);
            int frames = 0; Native.Child p = null;
            try
            {
                p = Native.Start(_s.Ffmpeg, _s.WatchArgs(j, gdi), Native.IsSystem ? "winsta0\\Default" : null);
                var child = p;
                using var reg = ct.Register(child.Kill);
                using var guard = new System.Threading.Timer(_ => { if (clock.Elapsed.TotalHours > MaxHours || _s.HasRealScreen && Native.IsSecure(Native.InputDesktop())) child.Kill(); }, null, 500, 500);
                _ = Task.Run(() => { try { using var r = new StreamReader(child.StdErr); while (r.ReadLine() != null) { } } catch { } });
                var b = new byte[WatchJudge.Cells];
                while (!ct.IsCancellationRequested)
                {
                    int n = 0, got;
                    while (n < b.Length && (got = p.StdOut.Read(b, n, b.Length - n)) > 0) n += got;
                    if (n < b.Length) break;
                    frames++; fails = 0;
                    if (_s.HasRealScreen && Native.IsSecure(Native.InputDesktop())) break;
                    if (judge.Feed(b, clock.Elapsed.TotalSeconds) is { } r) { State(j, r); return; }
                }
            }
            catch (Exception ex) { if (!ct.IsCancellationRequested) Log.Write("지켜보기 오류: " + ex.Message); }
            finally { p?.Dispose(); }
            if (ct.IsCancellationRequested) return;
            if (frames == 0 && ++fails == 3) gdi = true;
            if (fails >= 8) { State(j, "error"); return; }
            ct.WaitHandle.WaitOne(500);
        }
    }
}
