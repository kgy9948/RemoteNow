using System.Runtime.InteropServices;
using System.Text.Json;

namespace RemoteNow;

/// <summary>
/// 🧪 실험실 시스템 튜닝 (원격 연결 중에만). 바꾸기 전 값을 설정 폴더의 labs-backup.json 에 먼저 적고 바꾸며,
/// 연결이 모두 끝나거나 · 실험 기능을 끄거나 · '모두 되돌리기' · 앱 제거(--revert-labs) 때 그 값으로 정확히 되돌린다.
/// 앱이 강제로 끝나 되돌리지 못했으면 다음에 켤 때 되돌린다.
/// </summary>
public sealed class LabTweaks
{
    public sealed class Tweak
    {
        public string Key;
        /// <summary>지금 값 (백업용 문자열)</summary>
        public Func<string> Read;
        /// <summary>튜닝 값으로 바꾸기</summary>
        public Action Apply;
        /// <summary>백업해 둔 값으로 되돌리기</summary>
        public Action<string> Restore;
    }

    public const string FileName = "labs-backup.json";
    /// <summary>시스템 값을 바꾸는 실험 기능 (켤 때 경고 창)</summary>
    public static readonly string[] SystemKeys = { "lab.lightVisuals", "lab.wifiPerf" };

    readonly string _file;
    readonly Dictionary<string, Tweak> _tweaks;
    readonly object _gate = new();
    public string LastError { get; private set; }

    public LabTweaks(string dir, IEnumerable<Tweak> tweaks = null)
    {
        _file = Path.Combine(dir, FileName);
        _tweaks = (tweaks ?? Real()).ToDictionary(t => t.Key);
    }

    Dictionary<string, string> Load()
    {
        try { if (File.Exists(_file)) return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_file)) ?? new(); }
        catch (Exception ex) { Log.Write("실험실 백업을 읽지 못함: " + ex.Message); }
        return new();
    }

    void Save(Dictionary<string, string> b)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file));
        if (b.Count == 0) { File.Delete(_file); return; }
        var tmp = _file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(b));
        File.Move(tmp, _file, true);
    }

    /// <summary>지금 바뀌어 있는(백업이 있는) 튜닝</summary>
    public string[] Active() { lock (_gate) return Load().Keys.ToArray(); }

    /// <summary>튜닝 하나를 켜거나 되돌린다. 실패하면 false (LastError)</summary>
    public bool Set(string key, bool on)
    {
        if (!_tweaks.TryGetValue(key, out var t)) return false;
        lock (_gate)
        {
            var b = Load();
            try
            {
                if (on && !b.ContainsKey(key))
                {
                    var orig = t.Read();
                    b[key] = orig; Save(b);          // 바꾸기 전에 원래 값부터 저장
                    try { t.Apply(); }
                    catch { try { t.Restore(orig); } catch { } b.Remove(key); Save(b); throw; }
                    Log.Write($"실험실 {key}: 바꿈 (원래 값 {orig})");
                }
                else if (!on && b.TryGetValue(key, out var orig))
                {
                    t.Restore(orig);
                    b.Remove(key); Save(b);
                    Log.Write($"실험실 {key}: 되돌림 ({orig})");
                }
                return true;
            }
            catch (Exception ex)
            {
                LastError = $"{key}: {ex.Message}";
                Log.Write("실험실 튜닝 실패 " + LastError);
                return false;
            }
        }
    }

    /// <summary>바꿔 둔 것을 전부 원래대로 (모르는 키는 백업에 그대로 남김)</summary>
    public bool RevertAll()
    {
        bool ok = true;
        foreach (var k in Active()) ok &= Set(k, false);
        return ok;
    }

    /// <summary>앱 제거 · 서비스 해제 때: 그 설정 폴더의 백업으로 되돌린다</summary>
    public static void RevertDir(string dir)
    {
        try { if (File.Exists(Path.Combine(dir, FileName))) new LabTweaks(dir).RevertAll(); }
        catch (Exception ex) { Log.Write("실험실 되돌리기 실패: " + ex.Message); }
    }

    // ───────────── 실제 튜닝 ─────────────

    static IEnumerable<Tweak> Real() => new[]
    {
        new Tweak { Key = "lab.lightVisuals", Read = Visuals.Read, Apply = Visuals.Off, Restore = Visuals.Restore },
        new Tweak { Key = "lab.wifiPerf", Read = WifiPower.Read, Apply = WifiPower.MaxPerformance, Restore = WifiPower.Restore },
    };

    /// <summary>
    /// Windows 애니메이션 (SystemParametersInfo). 사용자 프로필에는 쓰지 않고 지금 로그인 세션에만 바꾼다
    /// (fWinIni = 0) → 되돌리지 못해도 로그아웃 · 다시 시작하면 원래대로.
    /// </summary>
    public static class Visuals
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint uiParam, ref int pv, uint winIni);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint uiParam, IntPtr pv, uint winIni);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint uiParam, ref AnimInfo pv, uint winIni);
        [StructLayout(LayoutKind.Sequential)] struct AnimInfo { public uint cbSize; public int iMinAnimate; }

        // 이름 · GET · SET (BOOL 값)
        static readonly (string name, uint get, uint set)[] Bools =
        {
            ("clientArea", 0x1042, 0x1043),   // SPI_GET/SETCLIENTAREAANIMATION
            ("menu", 0x1002, 0x1003),         // SPI_GET/SETMENUANIMATION
            ("combo", 0x1004, 0x1005),        // SPI_GET/SETCOMBOBOXANIMATION
            ("listSmooth", 0x1006, 0x1007),   // SPI_GET/SETLISTBOXSMOOTHSCROLLING
            ("tooltip", 0x1016, 0x1017),      // SPI_GET/SETTOOLTIPANIMATION
            ("selFade", 0x1014, 0x1015),      // SPI_GET/SETSELECTIONFADE
        };
        const uint SPI_GETANIMATION = 0x48, SPI_SETANIMATION = 0x49;

        public static string Read()
        {
            var d = new Dictionary<string, int>();
            foreach (var (name, get, _) in Bools)
            {
                int v = 0;
                if (!SystemParametersInfo(get, 0, ref v, 0)) throw new InvalidOperationException("SystemParametersInfo " + name);
                d[name] = v != 0 ? 1 : 0;
            }
            var ai = new AnimInfo { cbSize = (uint)Marshal.SizeOf<AnimInfo>() };
            if (!SystemParametersInfo(SPI_GETANIMATION, ai.cbSize, ref ai, 0)) throw new InvalidOperationException("SystemParametersInfo minMax");
            d["minMax"] = ai.iMinAnimate != 0 ? 1 : 0;
            return JsonSerializer.Serialize(d);
        }

        static void Write(Dictionary<string, int> d)
        {
            foreach (var (name, _, set) in Bools)
                if (d.TryGetValue(name, out var v)) SystemParametersInfo(set, 0, (IntPtr)v, 0);
            if (d.TryGetValue("minMax", out var mm))
            {
                var ai = new AnimInfo { cbSize = (uint)Marshal.SizeOf<AnimInfo>(), iMinAnimate = mm };
                SystemParametersInfo(SPI_SETANIMATION, ai.cbSize, ref ai, 0);
            }
        }

        public static void Off() => Write(Bools.Select(b => b.name).Append("minMax").ToDictionary(n => n, _ => 0));
        public static void Restore(string saved) => Write(JsonSerializer.Deserialize<Dictionary<string, int>>(saved));
    }

    /// <summary>
    /// 전원 계획 '무선 어댑터 설정 › 절전 모드' (AC · 배터리). 바꾼 그 전원 계획에 원래 값을 그대로 다시 쓴다.
    /// 0 = 최대 성능 · 1 = 낮은 절전 · 2 = 중간 절전 · 3 = 최대 절전
    /// </summary>
    public static class WifiPower
    {
        static readonly Guid Sub = new("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1"), Setting = new("12bbebe6-58d6-4636-95bb-3217ef867c1a");
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr h);

        sealed record Saved(string Scheme, uint Ac, uint Dc);

        static Guid Active()
        {
            Check(PowerGetActiveScheme(IntPtr.Zero, out var p), "PowerGetActiveScheme");
            try { return Marshal.PtrToStructure<Guid>(p); } finally { LocalFree(p); }
        }
        static void Check(uint err, string what) { if (err != 0) throw new InvalidOperationException($"{what} 오류 {err}" + (err == 5 ? " (권한 없음 — 관리자 · 서비스 방식에서 쓰세요)" : "")); }

        public static string Read()
        {
            var s = Active(); Guid sub = Sub, set = Setting;
            Check(PowerReadACValueIndex(IntPtr.Zero, ref s, ref sub, ref set, out var ac), "PowerReadACValueIndex");
            Check(PowerReadDCValueIndex(IntPtr.Zero, ref s, ref sub, ref set, out var dc), "PowerReadDCValueIndex");
            return JsonSerializer.Serialize(new Saved(s.ToString(), ac, dc));
        }

        static void Write(Guid scheme, uint ac, uint dc)
        {
            Guid sub = Sub, set = Setting;
            Check(PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, ac), "PowerWriteACValueIndex");
            Check(PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, dc), "PowerWriteDCValueIndex");
            var a = Active();
            if (a == scheme) Check(PowerSetActiveScheme(IntPtr.Zero, ref a), "PowerSetActiveScheme");   // 지금 쓰는 계획이면 바로 적용
        }

        public static void MaxPerformance() => Write(Active(), 0, 0);
        public static void Restore(string saved)
        {
            var s = JsonSerializer.Deserialize<Saved>(saved);
            Write(Guid.Parse(s.Scheme), s.Ac, s.Dc);
        }
    }
}

/// <summary>🧪 원격 연결 중 PC 절전 · 화면 꺼짐 막기 (전원 요청: 시스템 값을 바꾸지 않고, 앱이 끝나면 Windows 가 저절로 풂)</summary>
public static class KeepAwake
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ReasonContext { public uint Version; public uint Flags; public string Reason; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr PowerCreateRequest(ref ReasonContext ctx);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool PowerSetRequest(IntPtr h, int type);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool PowerClearRequest(IntPtr h, int type);
    const int DisplayRequired = 0, SystemRequired = 1;
    static IntPtr _h; static bool _on;
    static readonly object Gate = new();

    public static void Set(bool on)
    {
        lock (Gate)
        {
            if (on == _on) return;
            if (_h == IntPtr.Zero)
            {
                var ctx = new ReasonContext { Version = 0, Flags = 1 /* POWER_REQUEST_CONTEXT_SIMPLE_STRING */, Reason = "RemoteNow: remote session" };
                _h = PowerCreateRequest(ref ctx);
                if (_h == IntPtr.Zero || _h == new IntPtr(-1)) { _h = IntPtr.Zero; Log.Write("절전 막기 요청을 만들지 못함"); return; }
            }
            if (on) { PowerSetRequest(_h, SystemRequired); PowerSetRequest(_h, DisplayRequired); }
            else { PowerClearRequest(_h, DisplayRequired); PowerClearRequest(_h, SystemRequired); }
            _on = on;
            Log.Write(on ? "실험실: 원격 연결 중 절전 막기 켬" : "실험실: 절전 막기 풂");
        }
    }
}
