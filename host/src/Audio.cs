using System.Net.WebSockets;
using System.Text.Json;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace RemoteNow;

/// <summary>PC 소리 (기본 출력 장치 루프백) → 16비트 스테레오 PCM 을 20ms 묶음으로 보낸다. 듣는 사람이 없으면 캡처를 멈춘다</summary>
public sealed class AudioOut
{
    readonly object _gate = new();
    readonly List<System.Threading.Channels.ChannelWriter<byte[]>> _listeners = new();
    WasapiLoopbackCapture _cap; string _device; System.Threading.Timer _look;
    int _rate = 48000;

    /// <summary>헤드폰을 꽂는 등 기본 출력이 바뀌거나 캡처가 멈추면 새 장치로 다시 (예전에는 모두 소리를 끌 때까지 조용했음). 소리 규격은 연결할 때 알려 주므로, 듣던 연결을 끝내 기기가 다시 붙게 한다</summary>
    static string DefaultDevice() { try { using var e = new MMDeviceEnumerator(); using var d = e.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); return d.ID; } catch { return null; } }
    void Look()
    {
        var now = DefaultDevice();
        lock (_gate)
        {
            if (_listeners.Count == 0 || _cap != null && now == _device) return;
            Log.Write("소리: 출력 장치가 바뀌어 다시 시작");
            foreach (var l in _listeners) l.TryComplete();
            StopCapture();
        }
    }

    public async Task Serve(WebSocket ws, CancellationToken ct)
    {
        var ch = System.Threading.Channels.Channel.CreateBounded<byte[]>(new System.Threading.Channels.BoundedChannelOptions(50) { FullMode = System.Threading.Channels.BoundedChannelFullMode.DropOldest });
        lock (_gate)
        {
            _listeners.Add(ch.Writer);
            if (_cap == null) StartCapture();
            _look ??= new System.Threading.Timer(_ => Look(), null, 2000, 2000);
        }
        try
        {
            await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { t = "audio", rate = _rate, ch = 2 }), WebSocketMessageType.Text, true, ct);
            while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                var b = await ch.Reader.ReadAsync(ct);
                await ws.SendAsync(b, WebSocketMessageType.Binary, true, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        catch (System.Threading.Channels.ChannelClosedException) { }
        finally
        {
            lock (_gate)
            {
                _listeners.Remove(ch.Writer);
                if (_listeners.Count == 0) { StopCapture(); _look?.Dispose(); _look = null; }
            }
        }
    }

    void StartCapture()
    {
        try
        {
            _device = DefaultDevice(); _cap = new WasapiLoopbackCapture();
            var cap = _cap;
            var fmt = _cap.WaveFormat;
            _rate = fmt.SampleRate;
            int chs = fmt.Channels;
            bool isFloat = fmt.Encoding == WaveFormatEncoding.IeeeFloat || (fmt is WaveFormatExtensible ex && ex.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71"));
            int bps = fmt.BitsPerSample / 8;
            _cap.DataAvailable += (s, e) =>
            {
                int frames = e.BytesRecorded / (bps * chs);
                if (frames == 0) return;
                var outb = new byte[frames * 4];
                for (int i = 0; i < frames; i++)
                {
                    for (int c = 0; c < 2; c++)
                    {
                        int src = i * chs + Math.Min(c, chs - 1);
                        float v = isFloat ? BitConverter.ToSingle(e.Buffer, src * 4)
                                : bps == 2 ? BitConverter.ToInt16(e.Buffer, src * 2) / 32768f
                                : bps == 4 ? BitConverter.ToInt32(e.Buffer, src * 4) / 2147483648f : 0;
                        short sv = (short)Math.Clamp((int)(v * 32767), -32768, 32767);
                        outb[i * 4 + c * 2] = (byte)sv; outb[i * 4 + c * 2 + 1] = (byte)(sv >> 8);
                    }
                }
                lock (_gate) foreach (var l in _listeners) l.TryWrite(outb);
            };
            _cap.RecordingStopped += (s, e) => { if (e.Exception != null) Log.Write("소리 캡처 멈춤: " + e.Exception.Message); if (_cap == cap) _device = null; };   // 다음 살펴보기 때 다시
            _cap.StartRecording();
        }
        catch (Exception ex) { Log.Write("소리 캡처를 시작하지 못함: " + ex.Message); _cap = null; }
    }

    void StopCapture()
    {
        try { _cap?.StopRecording(); _cap?.Dispose(); } catch { }
        _cap = null;
    }
}
