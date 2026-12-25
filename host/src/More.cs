using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace RemoteNow;

/// <summary>
/// 기기마다 PC 에 두는 작은 자료 (자리 · 손짓 · 붙여넣기 서랍). 주소가 달라도(집 Wi-Fi · VPN · P2P) 같은 기기에는 같은 목록이 보이게.
/// 설정과 다른 파일(device-notes.json)이라 버그 리포트에 들어가지 않고, 페어링을 지우면 함께 지워진다.
/// </summary>
public sealed class DeviceStore
{
    public sealed class Item { public string V { get; set; } public long At { get; set; } }
    public static readonly string[] Keys = { "views", "gestures", "drawer" };
    public const int MaxChars = 32 * 1024;
    const string FileName = "device-notes.json";
    static readonly JsonSerializerOptions Opt = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    readonly Func<IEnumerable<string>> _paired;
    readonly object _gate = new();
    Dictionary<string, Dictionary<string, Item>> _all;   // 처음 쓸 때 읽음

    public DeviceStore(Func<IEnumerable<string>> pairedIds) { _paired = pairedIds; }

    static Dictionary<string, Dictionary<string, Item>> Read(string dir)
    {
        try { var f = Path.Combine(dir, FileName); if (File.Exists(f)) return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Item>>>(File.ReadAllText(f), Opt) ?? new(); }
        catch (Exception ex) { Log.Write("기기 자료를 읽지 못함: " + ex.Message); }
        return new();
    }
    static void Write(string dir, Dictionary<string, Dictionary<string, Item>> all)
    {
        var f = Path.Combine(dir, FileName);
        File.WriteAllText(f + ".tmp", JsonSerializer.Serialize(all, Opt));
        File.Move(f + ".tmp", f, true);
    }

    public Dictionary<string, Item> Get(string device)
    {
        lock (_gate) { _all ??= Read(Config.Dir); return _all.TryGetValue(device, out var d) ? new(d) : new(); }
    }

    /// <summary>더 새 것만 받는다. 받지 않았으면 이유 (null = 저장함)</summary>
    public string Set(string device, string key, string value, long at)
    {
        if (!Keys.Contains(key)) return "key";
        if (value == null || value.Length > MaxChars) return "size";
        try { using var _ = JsonDocument.Parse(value); } catch { return "format"; }
        at = Math.Min(at, DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeMilliseconds());   // 시계가 앞선 기기가 다음 저장을 막지 않게
        lock (_gate)
        {
            _all ??= Read(Config.Dir);
            var ids = _paired().ToHashSet();
            if (!ids.Contains(device)) return "device";
            foreach (var gone in _all.Keys.Where(k => !ids.Contains(k)).ToList()) _all.Remove(gone);
            if (!_all.TryGetValue(device, out var d)) _all[device] = d = new();
            if (d.TryGetValue(key, out var old) && old.At > at) return "old";
            d[key] = new Item { V = value, At = at };
            Write(Config.Dir, _all);
        }
        return null;
    }

    public void Forget(string device)
    {
        lock (_gate) { _all ??= Read(Config.Dir); if (_all.Remove(device)) try { Write(Config.Dir, _all); } catch (Exception ex) { Log.Write("기기 자료를 지우지 못함: " + ex.Message); } }
    }

    /// <summary>실행 방식을 바꿀 때 (사용자 폴더 ↔ 서비스 폴더): 기기 · 항목마다 더 새 것을 남김</summary>
    public static void Merge(string from, string to)
    {
        try
        {
            if (!File.Exists(Path.Combine(from, FileName))) return;
            var a = Read(from); var b = Read(to);
            foreach (var (id, items) in a)
            {
                if (!b.TryGetValue(id, out var d)) b[id] = d = new();
                foreach (var (k, it) in items) if (!d.TryGetValue(k, out var o) || o.At < it.At) d[k] = it;
            }
            Write(to, b);
        }
        catch (Exception ex) { Log.Write("기기 자료 합치기 실패: " + ex.Message); }
    }
}

/// <summary>지금 PC 가 얼마나 바쁜지 (지난번에 물은 뒤부터의 평균, 0~100)</summary>
public sealed class CpuMeter
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    long _idle, _total;
    public CpuMeter() { Read(); }
    public int Read()
    {
        if (!GetSystemTimes(out var i, out var k, out var u)) return -1;
        long total = k + u, di = i - _idle, dt = total - _total;   // kernel 에 idle 이 들어 있음
        _idle = i; _total = total;
        return dt <= 0 ? -1 : (int)Math.Clamp(100 - di * 100.0 / dt, 0, 100);
    }
}
