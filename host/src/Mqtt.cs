// 아주 작은 MQTT 3.1.1 클라이언트 (WebSocket 위, QoS 0): P2P 연결 신호용.
// 공개 중계 broker.emqx.io · broker.hivemq.com 을 쓴다. 내용은 P2P 쪽에서 AES-GCM 으로 암호화한 글이라 중계는 볼 수 없다.
using System.Net.WebSockets;
using System.Text;

namespace RemoteNow;

public sealed class Mqtt : IAsyncDisposable
{
    public static readonly string[] Brokers = { "wss://broker.emqx.io:8084/mqtt", "wss://broker.hivemq.com:8884/mqtt" };
    readonly ClientWebSocket _ws = new();
    readonly SemaphoreSlim _send = new(1, 1);
    public event Action<string, string> Message;   // topic, payload
    public string Broker;

    public static async Task<Mqtt> Connect(CancellationToken ct)
    {
        Exception last = null;
        var test = Program.Loopback ? Environment.GetEnvironmentVariable("FARHAND_TEST_BROKER") : null;   // 개발 시험용: 이 PC 안의 가짜 중계만
        foreach (var b in test != null ? new[] { test } : Program.Loopback ? Array.Empty<string>() : Brokers)
        {
            var m = new Mqtt();
            try { await m.Open(b, ct); return m; }
            catch (Exception ex) { last = ex; await m.DisposeAsync(); }
        }
        throw last ?? new Exception("no broker");
    }

    async Task Open(string url, CancellationToken ct)
    {
        Broker = url;
        _ws.Options.AddSubProtocol("mqtt");
        _ws.Options.KeepAliveInterval = TimeSpan.Zero;
        using var to = CancellationTokenSource.CreateLinkedTokenSource(ct); to.CancelAfter(8000);
        await _ws.ConnectAsync(new Uri(url), to.Token);
        var id = "rn-" + Guid.NewGuid().ToString("N")[..16];
        var vh = new List<byte> { 0, 4, (byte)'M', (byte)'Q', (byte)'T', (byte)'T', 4, 0x02, 0, 60 };
        vh.AddRange(Str(id));
        await Packet(0x10, vh.ToArray(), to.Token);
        var p = await Read(to.Token);
        if (p.type != 0x20 || p.body.Length < 2 || p.body[1] != 0) throw new Exception("CONNACK " + (p.body.Length > 1 ? p.body[1] : -1));
        _ = Task.Run(() => Loop(ct));
        _ = Task.Run(async () => { while (!ct.IsCancellationRequested && _ws.State == WebSocketState.Open) { try { await Task.Delay(30000, ct); await Packet(0xC0, Array.Empty<byte>(), ct); } catch { break; } } });
    }

    static byte[] Str(string s) { var b = Encoding.UTF8.GetBytes(s); return new[] { (byte)(b.Length >> 8), (byte)b.Length }.Concat(b).ToArray(); }

    async Task Packet(byte head, byte[] body, CancellationToken ct)
    {
        var len = new List<byte>(); int n = body.Length;
        do { byte d = (byte)(n % 128); n /= 128; if (n > 0) d |= 128; len.Add(d); } while (n > 0);
        var all = new byte[1 + len.Count + body.Length]; all[0] = head; len.CopyTo(all, 1); body.CopyTo(all, 1 + len.Count);
        await _send.WaitAsync(ct);
        try { await _ws.SendAsync(all, WebSocketMessageType.Binary, true, ct); } finally { _send.Release(); }
    }

    readonly MemoryStream _in = new();
    async Task<(int type, byte[] body)> Read(CancellationToken ct)
    {
        var buf = new byte[8192];
        while (true)
        {
            // 버퍼에 온전한 패킷이 있으면 꺼냄
            var a = _in.ToArray();
            if (a.Length >= 2)
            {
                int mul = 1, len = 0, i = 1; byte d;
                do { if (i >= a.Length) goto more; d = a[i++]; len += (d & 127) * mul; mul *= 128; } while ((d & 128) != 0);
                if (a.Length >= i + len)
                {
                    var body = a[i..(i + len)];
                    _in.SetLength(0); _in.Write(a, i + len, a.Length - i - len);
                    return (a[0] & 0xF0, body);
                }
            }
            more:
            var r = await _ws.ReceiveAsync(buf, ct);
            if (r.MessageType == WebSocketMessageType.Close) throw new WebSocketException("closed");
            _in.Write(buf, 0, r.Count);
        }
    }

    async Task Loop(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var (type, body) = await Read(ct);
                if (type != 0x30) continue;
                int tl = (body[0] << 8) | body[1];
                var topic = Encoding.UTF8.GetString(body, 2, tl);
                var payload = Encoding.UTF8.GetString(body, 2 + tl, body.Length - 2 - tl);
                try { Message?.Invoke(topic, payload); } catch { }
            }
        }
        catch { }
        Closed = true;
    }
    public bool Closed { get; private set; }

    ushort _pid = 1;
    public Task Subscribe(string topic, CancellationToken ct)
    {
        var b = new List<byte> { (byte)(_pid >> 8), (byte)_pid++ }; b.AddRange(Str(topic)); b.Add(0);
        return Packet(0x82, b.ToArray(), ct);
    }
    public Task Publish(string topic, string payload, CancellationToken ct)
    {
        var b = new List<byte>(Str(topic)); b.AddRange(Encoding.UTF8.GetBytes(payload));
        return Packet(0x30, b.ToArray(), ct);
    }

    public async ValueTask DisposeAsync()
    {
        try { if (_ws.State == WebSocketState.Open) { await Packet(0xE0, Array.Empty<byte>(), CancellationToken.None); await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } } catch { }
        _ws.Dispose();
    }
}
