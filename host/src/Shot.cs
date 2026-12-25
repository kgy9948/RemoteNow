using System.Drawing;
using System.Drawing.Imaging;

namespace RemoteNow;

/// <summary>개발용: --shot &lt;폴더&gt; [ko|en] → 창의 각 페이지를 화면 밖에서 그려 PNG 로 (가짜 주소 · PIN, 웹사이트 스크린샷용)</summary>
public static class Shot
{
    sealed class DemoCore : ICore
    {
        public event Action Changed { add { } remove { } }
        public Status GetStatus() => new()
        {
            Name = "MY-PC", Port = 48300, Pin = "482 913".Replace(" ", ""), PinExpires = DateTime.Now.AddMinutes(9).AddSeconds(41), Mode = "system",
            Fingerprint = "6AFD9A9DC9486B48AD704139E1A2B3C4D5E6F708192A3B4C5D6E7F8091A2B3C4", Ffmpeg = @"C:\ffmpeg\ffmpeg.exe", Encoder = "h264_amf", Version = Program.Version,
            Addresses = new() { new() { Ip = "192.168.0.10", Kind = "lan", Name = "Wi-Fi" }, new() { Ip = "100.64.0.10", Kind = "vpn", Name = "Tailscale" } },
            Devices = new() { new() { Id = "a", Name = "Galaxy Tab S9", LastSeen = DateTime.Now.AddMinutes(-3) }, new() { Id = "b", Name = "Galaxy S24 Ultra", LastSeen = DateTime.Now.AddDays(-1) } },
            Watches = new() { new() { DeviceId = "a", Device = "Galaxy Tab S9", Since = DateTime.Now.AddMinutes(-4), Mode = "stop" } },
            Sessions = new() { new() { Id = "s", Device = "Galaxy Tab S9", Ip = "192.168.0.21", Since = DateTime.Now.AddMinutes(-12) } }
        };
        public void NewPin() { } public void Forget(string id) { } public void Kick(string id) { } public void SetName(string n) { } public void SetQuality(int w, int f, int k) { } public void SetLab(string key, bool on) { } public void RevertLabs() { } public void SetNoPin(bool on) { } public void SetUpnp(bool on) { } public void StopWatch(string deviceId) { } public void SetP2p(bool on, bool newCode = false) { }
    }

    public static string Mode;   // 스크린샷: 실행 방식 라디오
    public static int Run(string dir, string lang)
    {
        Mode = "service";
        I18n.Init(lang);
        Directory.CreateDirectory(dir);
        var w = new MainWindow(new DemoCore(), false) { StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false };
        w.Show();
        foreach (var page in new[] { "home", "connect", "devices", "settings", "about" })
        {
            w.ShowPage(page);
            Application.DoEvents();
            using var bmp = new Bitmap(w.Width, w.Height);
            w.DrawToBitmap(bmp, new Rectangle(0, 0, w.Width, w.Height));
            bmp.Save(Path.Combine(dir, $"pc-{page}-{lang}.png"), ImageFormat.Png);
        }
        w.Exit();
        return 0;
    }
}
