using System.Collections.Concurrent;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

namespace RemoteNow;

/// <summary>
/// 입력 주입 (마우스 · 키보드 · 멀티 터치). 창이 없는 전용 스레드 하나에서 처리하고, 매번 지금 입력 데스크톱에 붙는다
/// → 서비스 모드(SYSTEM)에서는 UAC · 잠금 화면에도 입력이 들어가고, 관리자 권한이면 관리자 창도 조작된다.
/// 마우스 · 키보드 부분은 DeckNow 의 Input 을 그대로 가져왔다.
/// </summary>
public static class Input
{
    static readonly BlockingCollection<Action> Queue = new();
    const int Busy = 512;
    static IntPtr _desk;
    public static string Desktop { get; private set; } = "Default";
    static bool _touchReady;
    static System.Threading.Timer _touchWatch;
    static long _lastTouchMsg;

    static Input()
    {
        var t = new Thread(Loop) { IsBackground = true, Name = "input" };
        t.Start();
        // 손가락을 댄 채로 연결이 끊기면 PC 쪽 터치가 눌린 채 남지 않게: 2초 동안 터치 소식이 없으면 취소
        // (클라이언트는 손가락이 닿아 있는 동안 0.1초마다 위치를 다시 보냄)
        _touchWatch = new System.Threading.Timer(_ =>
        {
            if (Contacts.Count > 0 && Environment.TickCount64 - _lastTouchMsg > 2000)
                Post(() => { if (Contacts.Count > 0) Touch(Contacts.Keys.Select(id => (id, 0.0, 0.0, "cancel")).ToList(), Rectangle.Empty); });
        }, null, 1000, 1000);
    }

    static void Loop()
    {
        foreach (var a in Queue.GetConsumingEnumerable())
        {
            try
            {
                var now = Native.InputDesktop();
                if (!string.Equals(now, Desktop, StringComparison.OrdinalIgnoreCase) || _desk == IntPtr.Zero)
                {
                    var got = Native.AttachThreadToInputDesktop(ref _desk);
                    if (got != null) { Desktop = got; _touchReady = false; }
                }
                a();
            }
            catch (Exception ex) { Log.Write("입력 오류: " + ex.Message); }
        }
    }

    /// <summary>밀리면 움직임만 버림 (지연이 쌓이지 않게). 떼는 것을 버리면 키 · 버튼이 눌린 채로 남는다</summary>
    static void Post(Action a, bool move = false) { if (Queue.Count < (move ? Busy : Busy * 16)) Queue.Add(a); }

    // ── 메시지 처리 (웹 클라이언트 · 앱 공통) ──
    public static void Handle(JsonNode n)
    {
        if (n == null) return;
        if (Program.DryInput) { try { File.AppendAllText(Path.Combine(Config.Dir, "dry-input.log"), n.ToJsonString() + Environment.NewLine); } catch { } return; }
        switch ((string)n["t"])
        {
            case "a": { double x = (double?)n["x"] ?? 0, y = (double?)n["y"] ?? 0; var r = Mon(n); Post(() => MoveTo(x, y, r), true); break; }
            case "m": { int dx = (int)Math.Round((double?)n["dx"] ?? 0), dy = (int)Math.Round((double?)n["dy"] ?? 0); Post(() => Send(M(MOVE, dx, dy)), true); break; }
            case "b": { string b = (string)n["b"] ?? "left", a = (string)n["a"] ?? "click"; Post(() => Button(b, a)); break; }
            case "s": { int dy = (int)((double?)n["dy"] ?? 0), dx = (int)((double?)n["dx"] ?? 0); Post(() => { if (dy != 0) Send(M(WHEEL, data: dy)); if (dx != 0) Send(M(HWHEEL, data: dx)); }); break; }
            case "k": { string keys = (string)n["keys"] ?? ""; Post(() => Combo(keys)); break; }
            case "kd": { ushort vk = (ushort)((int?)n["vk"] ?? 0); if (vk != 0) Post(() => Send(K(vk, false))); break; }
            case "ku": { ushort vk = (ushort)((int?)n["vk"] ?? 0); if (vk != 0) Post(() => Send(K(vk, true))); break; }
            case "txt": { string s = (string)n["text"] ?? ""; Post(() => Text(s)); break; }
            case "touch":
            {
                var r = Mon(n);
                var pts = (n["pts"] as JsonArray)?.Select(p => (id: (int)((int?)p["id"] ?? 0), x: (double?)p["x"] ?? 0, y: (double?)p["y"] ?? 0, s: (string)p["s"] ?? "move")).ToList();
                _lastTouchMsg = Environment.TickCount64;
                if (pts != null && pts.Count > 0) Post(() => Touch(pts, r), pts.All(p => p.s == "move"));
                break;
            }
            case "release": Post(ReleaseAll); break;
            case "power": { string a = (string)n["a"] ?? ""; if (a is "lock" or "signout" or "restart" or "shutdown" or "sleep") Post(() => Power.Do(a)); break; }
        }
    }

    /// <summary>입력 스레드(지금 입력 데스크톱에 붙음)에서 PC 잠그기 (실험실: 연결이 끝나면 잠그기)</summary>
    public static void LockPc()
    {
        if (Program.DryInput) { try { File.AppendAllText(Path.Combine(Config.Dir, "dry-input.log"), "{\"t\":\"lock-on-disconnect\"}" + Environment.NewLine); } catch { } return; }
        Post(Power.Lock);
    }

    static Rectangle Mon(JsonNode n) => Screens.Rect((int?)n["mon"] ?? -1);

    // ── 마우스 · 키보드 (SendInput) ──
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public int mouseData; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public INPUTUNION u; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    const uint MOVE = 0x1, LDOWN = 0x2, LUP = 0x4, RDOWN = 0x8, RUP = 0x10, MDOWN = 0x20, MUP = 0x40, WHEEL = 0x800, HWHEEL = 0x1000, ABSOLUTE = 0x8000, VIRTUALDESK = 0x4000;
    const uint KEYUP = 0x2, UNICODE = 0x4, EXTENDED = 0x1;
    static void Send(params INPUT[] i) => SendInput((uint)i.Length, i, Marshal.SizeOf<INPUT>());
    static INPUT M(uint flags, int dx = 0, int dy = 0, int data = 0) => new() { type = 0, u = new INPUTUNION { mi = new MOUSEINPUT { dx = dx, dy = dy, dwFlags = flags, mouseData = data } } };

    static void MoveTo(double x, double y, Rectangle r)
    {
        int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
        double px = r.X + Math.Clamp(x, 0, 1) * (r.Width - 1), py = r.Y + Math.Clamp(y, 0, 1) * (r.Height - 1);
        int ax = (int)Math.Round((px - vx) * 65535.0 / Math.Max(1, vw - 1)), ay = (int)Math.Round((py - vy) * 65535.0 / Math.Max(1, vh - 1));
        Send(M(MOVE | ABSOLUTE | VIRTUALDESK, ax, ay));
    }

    static readonly HashSet<string> Held = new();
    static void Button(string button, string action)
    {
        uint down = button switch { "right" => RDOWN, "middle" => MDOWN, _ => LDOWN };
        uint up = button switch { "right" => RUP, "middle" => MUP, _ => LUP };
        switch (action)
        {
            case "down": Held.Add(button); Send(M(down)); break;
            case "up": Held.Remove(button); Send(M(up)); break;
            case "double": Send(M(down), M(up), M(down), M(up)); break;
            default: Send(M(down), M(up)); break;
        }
    }

    static readonly HashSet<ushort> HeldKeys = new();
    static readonly HashSet<ushort> Extended = new() { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0x5C, 0x5D, 0x6F, 0x90, 0xA3, 0xA5 };
    static INPUT K(ushort vk, bool up)
    {
        if (up) HeldKeys.Remove(vk); else HeldKeys.Add(vk);
        uint flags = up ? KEYUP : 0;
        if (Extended.Contains(vk) || (vk >= 0xA6 && vk <= 0xB7)) flags |= EXTENDED;
        return new INPUT { type = 1, u = new INPUTUNION { ki = new KEYBDINPUT { wVk = vk, wScan = (ushort)MapVirtualKey(vk, 0), dwFlags = flags } } };
    }

    /// <summary>연결이 끊기면 눌린 채로 남은 키 · 버튼 · 터치를 모두 뗀다</summary>
    static void ReleaseAll()
    {
        foreach (var vk in HeldKeys.ToList()) Send(K(vk, true));
        foreach (var b in Held.ToList()) Button(b, "up");
        if (Contacts.Count > 0) Touch(Contacts.Keys.Select(id => (id, Contacts[id].X / 1.0, Contacts[id].Y / 1.0, "cancel")).ToList(), Rectangle.Empty);
    }
    public static void Release()
    {
        if (Program.DryInput) { try { File.AppendAllText(Path.Combine(Config.Dir, "dry-input.log"), "{\"t\":\"released\"}" + Environment.NewLine); } catch { } return; }
        Post(ReleaseAll);
    }

    /// <summary>"ctrl+alt+del", "win+d", "alt+tab" 같은 조합</summary>
    static void Combo(string combo)
    {
        var keys = combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Vk).Where(v => v != 0).ToList();
        if (keys.Count == 0) return;
        if (combo.Replace(" ", "").Equals("ctrl+alt+del", StringComparison.OrdinalIgnoreCase) && Sas.Try()) return;
        var seq = new List<INPUT>();
        foreach (var k in keys) seq.Add(K(k, false));
        for (int i = keys.Count - 1; i >= 0; i--) seq.Add(K(keys[i], true));
        Send(seq.ToArray());
    }

    static void Text(string text)
    {
        var seq = new List<INPUT>();
        foreach (char c in text)
        {
            if (c == '\r') continue;   // Windows 줄 끝 (\r\n) 이 두 줄로 들어가지 않게
            if (c is '\n' or '\t') { ushort vk = c == '\n' ? (ushort)0x0D : (ushort)0x09; seq.Add(K(vk, false)); seq.Add(K(vk, true)); continue; }
            seq.Add(new INPUT { type = 1, u = new INPUTUNION { ki = new KEYBDINPUT { wScan = c, dwFlags = UNICODE } } });
            seq.Add(new INPUT { type = 1, u = new INPUTUNION { ki = new KEYBDINPUT { wScan = c, dwFlags = UNICODE | KEYUP } } });
        }
        if (seq.Count > 0) Send(seq.ToArray());
    }

    public static ushort Vk(string name)
    {
        name = name.Trim().ToLowerInvariant();
        if (name.Length == 1 && ";=,-./`[\\]'".IndexOf(name[0]) is >= 0 and int oem) return new ushort[] { 186, 187, 188, 189, 190, 191, 192, 219, 220, 221, 222 }[oem];   // Ctrl + - 처럼 기호와 함께
        if (name.Length == 1) { char c = char.ToUpperInvariant(name[0]); if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return c; }
        if (name.Length >= 2 && name[0] == 'f' && int.TryParse(name[1..], out int fn) && fn is >= 1 and <= 24) return (ushort)(0x70 + fn - 1);
        if (name.StartsWith("vk") && ushort.TryParse(name[2..], out ushort raw)) return raw;
        return name switch
        {
            "ctrl" or "control" => 0x11, "shift" => 0x10, "alt" => 0x12, "win" or "meta" => 0x5B,
            "enter" => 0x0D, "esc" or "escape" => 0x1B, "tab" => 0x09, "space" => 0x20, "backspace" => 0x08,
            "delete" or "del" => 0x2E, "insert" => 0x2D, "home" => 0x24, "end" => 0x23, "pageup" => 0x21, "pagedown" => 0x22,
            "left" => 0x25, "up" => 0x26, "right" => 0x27, "down" => 0x28, "printscreen" => 0x2C, "hangul" => 0x15, "hanja" => 0x19,
            "volup" => 0xAF, "voldown" => 0xAE, "mute" => 0xAD, "playpause" => 0xB3, "next" => 0xB0, "prev" => 0xB1,
            _ => 0
        };
    }

    // ── 터치 (InjectTouchInput) ──
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)]
    struct POINTER_INFO
    {
        public int pointerType; public uint pointerId, frameId; public int pointerFlags; public IntPtr sourceDevice, hwndTarget;
        public POINT ptPixelLocation, ptHimetricLocation, ptPixelLocationRaw, ptHimetricLocationRaw;
        public uint dwTime, historyCount; public int InputData; public uint dwKeyStates; public ulong PerformanceCount; public int ButtonChangeType;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct POINTER_TOUCH_INFO { public POINTER_INFO pointerInfo; public uint touchFlags, touchMask; public RECT rcContact, rcContactRaw; public uint orientation, pressure; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool InitializeTouchInjection(uint maxCount, uint mode);
    [DllImport("user32.dll", SetLastError = true)] static extern bool InjectTouchInput(uint count, [In] POINTER_TOUCH_INFO[] contacts);
    const int F_INRANGE = 0x2, F_INCONTACT = 0x4, F_DOWN = 0x10000, F_UPDATE = 0x20000, F_UP = 0x40000, F_CANCELED = 0x8000;

    static readonly Dictionary<int, Point> Contacts = new();

    /// <summary>pts: 이번에 바뀐 손가락들 (x · y 는 모니터 기준 0..1, s = down · move · up · cancel). 나머지 닿아 있는 손가락은 그대로 함께 보낸다</summary>
    static void Touch(List<(int id, double x, double y, string s)> pts, Rectangle r)
    {
        if (!_touchReady) { _touchReady = InitializeTouchInjection(10, 1 /* TOUCH_FEEDBACK_DEFAULT */); if (!_touchReady) { Log.Write("터치 주입을 켜지 못함: " + Marshal.GetLastWin32Error()); return; } }
        var frame = new Dictionary<int, (Point p, int flags)>();
        foreach (var kv in Contacts) frame[kv.Key] = (kv.Value, F_UPDATE | F_INRANGE | F_INCONTACT);
        foreach (var p in pts)
        {
            int id = Math.Clamp(p.id, 0, 9);
            var pt = r.IsEmpty ? (Contacts.TryGetValue(id, out var old) ? old : Point.Empty)
                               : new Point((int)Math.Round(r.X + Math.Clamp(p.x, 0, 1) * (r.Width - 1)), (int)Math.Round(r.Y + Math.Clamp(p.y, 0, 1) * (r.Height - 1)));
            switch (p.s)
            {
                case "down": if (Contacts.ContainsKey(id)) frame[id] = (Contacts[id], F_UP); else frame[id] = (pt, F_DOWN | F_INRANGE | F_INCONTACT); break;
                case "up": if (Contacts.ContainsKey(id)) frame[id] = (pt, F_UP); break;
                case "cancel": if (Contacts.ContainsKey(id)) frame[id] = (Contacts[id], F_UP | F_CANCELED); break;
                default: if (Contacts.ContainsKey(id)) frame[id] = (pt, F_UPDATE | F_INRANGE | F_INCONTACT); break;
            }
        }
        var arr = frame.Select(kv =>
        {
            var info = new POINTER_TOUCH_INFO();
            info.pointerInfo.pointerType = 2; info.pointerInfo.pointerId = (uint)kv.Key; info.pointerInfo.pointerFlags = kv.Value.flags;
            info.pointerInfo.ptPixelLocation = new POINT { X = kv.Value.p.X, Y = kv.Value.p.Y };
            info.touchMask = 0x1 | 0x2 | 0x4; info.orientation = 90; info.pressure = 32000;
            info.rcContact = new RECT { L = kv.Value.p.X - 2, T = kv.Value.p.Y - 2, R = kv.Value.p.X + 2, B = kv.Value.p.Y + 2 };
            return info;
        }).ToArray();
        if (arr.Length > 0 && !InjectTouchInput((uint)arr.Length, arr)) Log.Write("터치 주입 실패: " + Marshal.GetLastWin32Error());
        foreach (var kv in frame)
        {
            if ((kv.Value.flags & F_UP) != 0) Contacts.Remove(kv.Key);
            else Contacts[kv.Key] = kv.Value.p;
        }
    }
}

/// <summary>Ctrl+Alt+Del (보안 주의 시퀀스): 서비스 모드(SYSTEM)에서 sas.dll 의 SendSAS 로. 안 되면 false → 키 조합으로</summary>
public static class Sas
{
    [DllImport("sas.dll")] static extern void SendSAS(bool asUser);
    public static bool Try()
    {
        if (!Native.IsSystem) return false;
        try { SendSAS(false); return true; } catch { return false; }
    }
}

/// <summary>모니터 목록 (EnumDisplayMonitors 순서 = DXGI 출력 순서와 대개 같음)</summary>
public static class Screens
{
    public sealed record Mon(string Device, Rectangle Rect, bool Primary);
    [StructLayout(LayoutKind.Sequential)] struct RECTW { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX { public int cbSize; public RECTW rcMonitor, rcWork; public int dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice; }
    delegate bool EnumProc(IntPtr h, IntPtr hdc, ref RECTW r, IntPtr d);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, EnumProc cb, IntPtr d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr h, ref MONITORINFOEX mi);

    public static bool TestTurned;   // 시험: 모니터 하나를 빼고 남은 것을 세로로
    public static List<Mon> List()
    {
        if (Program.TestScreen != null) return TestTurned ? new() { new("TEST1", new(0, 0, 1080, 1920), true) } : new() { new("TEST1", new(0, 0, 1920, 1080), true), new("TEST2", new(1920, 0, 1280, 720), false) };
        var list = new List<Mon>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr hdc, ref RECTW r, IntPtr d) =>
        {
            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfoW(h, ref mi)) list.Add(new Mon(mi.szDevice, Rectangle.FromLTRB(mi.rcMonitor.L, mi.rcMonitor.T, mi.rcMonitor.R, mi.rcMonitor.B), (mi.dwFlags & 1) != 0));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static Rectangle Rect(int idx)
    {
        var s = List();
        if (s.Count == 0) return new Rectangle(0, 0, 1920, 1080);
        return (idx >= 0 && idx < s.Count ? s[idx] : s.FirstOrDefault(m => m.Primary) ?? s[0]).Rect;
    }
}
