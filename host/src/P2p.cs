// P2P 직접 연결 (자체 VPN 대신): 포트포워딩 · 서버 · 계정 없이 인터넷 너머의 폰 · 브라우저와 직접 연결.
//
// 1) 연결 코드 = 방 이름(16바이트) + 비밀 키(32바이트). PC 설정에서 보여 주고(QR), 같은 Wi-Fi 로 연결한 기기에는 자동으로 넘겨 준다.
// 2) 신호: 공개 MQTT 중계(broker.emqx.io · broker.hivemq.com, WebSocket)의 주제 "namu/rn/<방 이름 해시>" 로 offer/answer 를 주고받는다. 내용은 AES-GCM(비밀 키)로 암호화 — 중계는 내용을 볼 수 없음.
// 3) WebRTC (STUN 으로 NAT 뚫기) 데이터 채널 하나마다 PC 안의 wss://127.0.0.1:<포트>/ws 하나를 이어 준다 → 화면 · 소리 · 입력은 기존 그대로.
//    페어링은 데이터 채널 "pair" 로: PIN 이 꼭 필요 ('PIN 없이 연결' 은 같은 망에서만).
// 4) 데이터 채널 메시지는 16KB 조각: 첫 바이트 = 1(바이너리) | 2(뒤에 더 있음) | 4(이 채널 끝: 내용 없음).
//    채널을 닫는 것만으로는 상대가 알지 못해 (SCTP 스트림 닫기가 전해지지 않음), 끝났다는 것을 직접 말해 준다. 예전에는 화질을 바꿀 때마다 옛 화면이 계속 보내지고, PC 쪽이 끊으면 기기 화면이 멈춘 채로 남았다
// 대칭 NAT(일부 LTE · 회사망) 끼리는 중계(TURN) 없이 연결되지 않을 수 있다.
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SIPSorcery.Net;

namespace RemoteNow;

public sealed class P2p
{
    readonly Config _cfg; readonly Auth _auth; readonly Func<string> _fp;
    CancellationTokenSource _cts;
    public string State = "";
    public int Active;

    public P2p(Config cfg, Auth auth, Func<string> fp) { _cfg = cfg; _auth = auth; _fp = fp; }

    // ── 연결 코드 ──
    public static string NewCode() => B64(RandomNumberGenerator.GetBytes(16)) + "." + B64(RandomNumberGenerator.GetBytes(32));
    public static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public static byte[] UnB64(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4)); }
    static (string topic, byte[] key) Parse(string code)
    {
        var p = code.Split('.');
        var room = UnB64(p[0]); var key = UnB64(p[1]);
        return ("namu/rn/" + B64(SHA256.HashData(room))[..22], key);
    }
    static string Seal(byte[] key, string text)
    {
        var nonce = RandomNumberGenerator.GetBytes(12); var pt = Encoding.UTF8.GetBytes(text); var ct = new byte[pt.Length]; var tag = new byte[16];
        using var g = new AesGcm(key, 16); g.Encrypt(nonce, pt, ct, tag);
        return B64(nonce.Concat(ct).Concat(tag).ToArray());
    }
    static string Open(byte[] key, string sealedText)
    {
        var b = UnB64(sealedText); var nonce = b[..12]; var tag = b[^16..]; var ct = b[12..^16]; var pt = new byte[ct.Length];
        using var g = new AesGcm(key, 16); g.Decrypt(nonce, ct, tag, pt);
        return Encoding.UTF8.GetString(pt);
    }

    public void Start()
    {
        Stop();
        if (!_cfg.P2p || string.IsNullOrEmpty(_cfg.P2pCode)) return;
        var cts = _cts = new CancellationTokenSource();
        Task.Run(() => Listen(cts.Token));
    }
    public void Stop() { try { _cts?.Cancel(); } catch { } _cts = null; State = ""; }

    Mqtt _mq;
    /// <summary>중계(MQTT)의 주제를 듣다가 offer 가 오면 answer. 끊기면 5초 뒤 다시</summary>
    async Task Listen(CancellationToken ct)
    {
        var (topic, key) = Parse(_cfg.P2pCode);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var mq = _mq = await Mqtt.Connect(ct);
                mq.Message += (tp, msg) => { if (tp == topic) _ = Task.Run(() => OnOffer(key, topic, msg, ct)); };
                await mq.Subscribe(topic, ct);
                State = I18n.T("기다리는 중 (P2P)");
                Log.Write("P2P: 중계 " + mq.Broker);
                while (!ct.IsCancellationRequested && !mq.Closed) await Task.Delay(1000, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { State = I18n.T("중계에 연결하지 못함: ") + ex.Message; Log.Write("P2P 중계: " + ex.Message); }
            try { await Task.Delay(5000, ct); } catch { break; }
        }
    }

    async Task OnOffer(byte[] key, string topic, string sealedMsg, CancellationToken ct)
    {
        JsonNode o;
        try { o = JsonNode.Parse(Open(key, sealedMsg)); } catch { return; }   // 키가 다르거나 다른 메시지 → 무시
        if ((string)o?["t"] != "offer") return;
        string id = (string)o["id"]; if (string.IsNullOrEmpty(id) || id.Length > 40) return;
        long at = (long?)o["at"] ?? 0;
        if (Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - at) > 120) return;   // 오래된 offer (다시 보내기 공격) 무시
        Log.Write("P2P: 연결 요청 " + id);
        var pc = new RTCPeerConnection(Program.Loopback ? new RTCConfiguration { X_BindAddress = System.Net.IPAddress.Loopback } : new RTCConfiguration
        {
            iceServers = new List<RTCIceServer> { new() { urls = "stun:stun.l.google.com:19302" }, new() { urls = "stun:stun.cloudflare.com:3478" } },
            X_ICEIncludeAllInterfaceAddresses = true,
        });
        var gathered = new TaskCompletionSource();
        pc.onicegatheringstatechange += s => { if (s == RTCIceGatheringState.complete) gathered.TrySetResult(); };
        pc.ondatachannel += dc => Bridge(dc, ct);
        pc.onconnectionstatechange += s =>
        {
            Log.Write("P2P " + id + ": " + s);
            if (s == RTCPeerConnectionState.connected) { Interlocked.Increment(ref Active); State = I18n.T("P2P 연결됨"); }
            if (s is RTCPeerConnectionState.closed or RTCPeerConnectionState.failed or RTCPeerConnectionState.disconnected) { if (Interlocked.Decrement(ref Active) < 0) Active = 0; try { pc.close(); } catch { } }
        };
        var set = pc.setRemoteDescription(new RTCSessionDescriptionInit { type = RTCSdpType.offer, sdp = (string)o["sdp"] });
        if (set != SetDescriptionResultEnum.OK) { Log.Write("P2P offer 오류: " + set); pc.close(); return; }
        var answer = pc.createAnswer(null);
        await pc.setLocalDescription(answer);
        await Task.WhenAny(gathered.Task, Task.Delay(4000, ct));
        var reply = new JsonObject { ["t"] = "answer", ["sdp"] = pc.localDescription.sdp.ToString(), ["name"] = _cfg.HostName, ["version"] = Program.Version, ["fp"] = _fp(), ["at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        if (_mq != null) await _mq.Publish($"{topic}/{id}", Seal(key, reply.ToJsonString()), ct);
    }

    // ── 데이터 채널 ↔ 이 PC 의 /ws (또는 페어링) ──
    const int Chunk = 16000;
    static void SendDc(RTCDataChannel dc, byte[] data, bool binary)
    {
        for (int off = 0; off < data.Length || off == 0; off += Chunk)
        {
            int n = Math.Min(Chunk, data.Length - off);
            bool more = off + n < data.Length;
            var b = new byte[n + 1]; b[0] = (byte)((binary ? 1 : 0) | (more ? 2 : 0));
            Buffer.BlockCopy(data, off, b, 1, n);
            lock (dc) dc.send(b, 0, b.Length);
            if (data.Length == 0) break;
        }
    }

    void Bridge(RTCDataChannel dc, CancellationToken ct)
    {
        var buf = new MemoryStream();
        var inbox = System.Threading.Channels.Channel.CreateUnbounded<(byte[] data, bool binary)>();
        dc.onmessage += (_, _, data) =>
        {
            if (data == null || data.Length == 0) return;
            if ((data[0] & 4) != 0) { inbox.Writer.TryComplete(); return; }
            buf.Write(data, 1, data.Length - 1);
            if ((data[0] & 2) != 0) return;
            inbox.Writer.TryWrite((buf.ToArray(), (data[0] & 1) != 0)); buf.SetLength(0);
        };
        dc.onclose += () => inbox.Writer.TryComplete();
        string label = dc.label ?? "";
        if (label == "ctl") return;   // SCTP 협상용 (쓰지 않음)
        _ = Task.Run(async () =>
        {
            try
            {
                if (label.StartsWith("pair")) { await Pair(dc, inbox.Reader, ct); return; }
                using var ws = new ClientWebSocket();
                ws.Options.RemoteCertificateValidationCallback = (_, _, _, _) => true;   // 같은 PC 의 자체 인증서 (127.0.0.1)
                ws.Options.SetRequestHeader("X-RN-Via", "p2p");   // 연결 목록에 'P2P' 로 보이게 (루프백에서만 믿음)
                await ws.ConnectAsync(new Uri($"wss://127.0.0.1:{_cfg.Port}/ws"), ct);
                var toWs = Task.Run(async () =>
                {
                    try
                    {
                        await foreach (var (d, bin) in inbox.Reader.ReadAllAsync(ct))
                            await ws.SendAsync(d, bin ? WebSocketMessageType.Binary : WebSocketMessageType.Text, true, ct);
                        using var t = new CancellationTokenSource(2000); await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", t.Token); await Task.Delay(2000, ct);
                    }
                    catch { }
                    ws.Abort();   // 답이 없어도 이쪽 서버의 연결이 남지 않게
                });
                var rb = new byte[1 << 20]; var acc = new MemoryStream();
                while (ws.State == WebSocketState.Open && dc.readyState == RTCDataChannelState.open)
                {
                    var r = await ws.ReceiveAsync(rb, ct);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    acc.Write(rb, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    SendDc(dc, acc.ToArray(), r.MessageType == WebSocketMessageType.Binary); acc.SetLength(0);
                }
                await Task.WhenAny(toWs, Task.Delay(500));
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }   // 끊김
            catch (Exception ex) { Log.Write("P2P 채널 " + label + ": " + ex.Message); }
            finally { inbox.Writer.TryComplete(); try { lock (dc) dc.send(new byte[] { 4 }); await Task.Delay(300); dc.close(); } catch { } }
        });
    }

    /// <summary>"pair" 채널: {pin,name} → {token,name} / {error}. 같은 망이 아니므로 PIN 이 꼭 필요</summary>
    async Task Pair(RTCDataChannel dc, System.Threading.Channels.ChannelReader<(byte[] data, bool binary)> inbox, CancellationToken ct)
    {
        await foreach (var (d, _) in inbox.ReadAllAsync(ct))
        {
            JsonNode n; try { n = JsonNode.Parse(Encoding.UTF8.GetString(d)); } catch { continue; }
            var (token, err) = _auth.Pair((string)n?["pin"], (string)n?["name"], null);
            var res = token == null ? JsonSerializer.Serialize(new { error = err }) : JsonSerializer.Serialize(new { token, name = _cfg.HostName });
            SendDc(dc, Encoding.UTF8.GetBytes(res), false);
        }
    }
}
