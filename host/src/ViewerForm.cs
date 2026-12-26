using System.Drawing;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static RemoteNow.I18n;

namespace RemoteNow;

/// <summary>
/// Windows 클라이언트: 다른 PC 의 RemoteNow 웹 클라이언트를 WebView2 로 연다.
/// 그 PC 는 자체 서명 인증서라서, 처음 연결할 때 지문을 보여 주고 확인받아 저장 (이후 같은 지문만 허용, 바뀌면 경고).
/// </summary>
public sealed class ViewerForm : Form
{
    readonly string _addr;
    readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
    bool _full; FormWindowState _prevState; FormBorderStyle _prevBorder;
    string _fp = "";   // 이 PC 의 인증서 지문 (토큰 보관 열쇠)

    public ViewerForm(string addr)
    {
        _addr = addr;
        Config.Load().KnownHosts.TryGetValue(addr, out _fp); _fp ??= "";
        Text = $"FarHand — {addr}"; BackColor = Color.Black; ClientSize = new Size(1280, 760); StartPosition = FormStartPosition.CenterScreen;
        try { Icon = new Icon(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")); } catch { }
        Controls.Add(_web);
        HandleCreated += (s, e) => MainWindow.DarkTitle(this);
        Load += async (s, e) => await Init();
    }

    async Task Init()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Loopback ? Config.Dir : Config.LocalDir, "WebView2"));
            await _web.EnsureCoreWebView2Async(env);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, T("WebView2 런타임이 필요합니다 (Windows 11 에는 기본으로 있음): ") + ex.Message, "FarHand");
            Close(); return;
        }
        var w = _web.CoreWebView2;
        w.Settings.AreBrowserAcceleratorKeysEnabled = false;   // F5 · Ctrl+F 등도 원격 PC 로
        w.Settings.IsStatusBarEnabled = false;
        w.Settings.AreDefaultContextMenusEnabled = false;
        w.Settings.IsZoomControlEnabled = false;
        w.ServerCertificateErrorDetected += OnCert;
        w.ContainsFullScreenElementChanged += (s, e) => SetFull(w.ContainsFullScreenElement);
        w.WebMessageReceived += (s, e) =>
        {
            var m = e.TryGetWebMessageAsString();
            if (m == "fullscreen") SetFull(!_full);
            else if (m == "token?") { var c = Config.Load(); w.PostWebMessageAsString("token=" + (_fp.Length > 0 && c.HostTokens.TryGetValue(_fp.ToUpperInvariant(), out var t) ? t : "")); }
            else if (m != null && m.StartsWith("token:") && _fp.Length > 0)
            {
                var c = Config.Load(); var t = m[6..];
                if (t.Length == 0) c.HostTokens.Remove(_fp.ToUpperInvariant()); else c.HostTokens[_fp.ToUpperInvariant()] = t;
                c.Save();
            }
            else if (m != null && m.StartsWith("mac:"))   // 깨우기(Wake-on-LAN)용 MAC (그 PC 가 연결 때 알려 줌)
            {
                var macs = m[4..];
                var c = Config.Load();
                if (macs.Length > 0 && macs.Length < 200 && (!c.HostMacs.TryGetValue(_addr, out var old) || old != macs)) { c.HostMacs[_addr] = macs; c.Save(); }
            }
            else if (m == "close") Close();
        };
        w.NewWindowRequested += (s, e) => { e.Handled = true; try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri) { UseShellExecute = true }); } catch { } };
        var lang = English ? "en" : "ko";
        // 닿지 않으면 브라우저의 오류 페이지 대신 까닭과 다시 시도
        w.NavigationCompleted += (s, e) =>
        {
            if (e.IsSuccess || _refused || IsDisposed || e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
            if (MessageBox.Show(this, string.Format(T("{0} 에 연결하지 못했습니다.\n\n그 PC 가 켜져 있고 FarHand 가 실행 중인지, 주소가 맞는지 확인하세요."), _addr.StartsWith("p2p:") ? "P2P" : _addr), "FarHand", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) == DialogResult.Retry) go(); else Close();
        };
        void go() => w.Navigate(_addr.StartsWith("p2p:") ? $"https://kgy9948.github.io/FarHand/app/?client=win&lang={lang}#p2p={_addr[4..]}" : $"https://{_addr}/?client=win&lang={lang}");
        go();
    }
    bool _refused;

    void OnCert(object sender, CoreWebView2ServerCertificateErrorDetectedEventArgs e)
    {
        string fp;
        try { fp = Cert.Fingerprint(e.ServerCertificate.ToX509Certificate2()); } catch { e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; return; }
        var cfg = Config.Load();
        if (cfg.KnownHosts.TryGetValue(_addr, out var known))
        {
            if (string.Equals(known, fp, StringComparison.OrdinalIgnoreCase)) { _fp = fp; e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow; return; }
            var r = MessageBox.Show(this, string.Format(T("{0} 의 인증서가 바뀌었습니다.\n\n저장된 지문: {1}\n지금 지문: {2}\n\nFarHand 를 다시 설치했거나 설정을 지웠다면 정상입니다. 아니면 다른 기기가 그 PC 인 척하는 것일 수 있습니다. 그 PC 의 FarHand 홈 화면에 보이는 지문과 같을 때만 '예' 를 누르세요."), _addr, MainWindow.ShortFp(known), MainWindow.ShortFp(fp)), "FarHand", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) { _refused = true; e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; BeginInvoke(new Action(Close)); return; }
        }
        else if (cfg.KnownHosts.Values.Any(v => string.Equals(v, fp, StringComparison.OrdinalIgnoreCase)))
        {
            // 이 주소는 처음이지만 같은 지문의 PC 를 이미 믿었음 (내부망 IP ↔ VPN IP) → 묻지 않음
        }
        else
        {
            var r = MessageBox.Show(this, string.Format(T("{0} 에 처음 연결합니다.\n\n인증서 지문: {1}\n\n그 PC 의 FarHand 홈 화면에 보이는 지문과 같으면 '예' 를 누르세요."), _addr, MainWindow.ShortFp(fp)), "FarHand", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) { _refused = true; e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; BeginInvoke(new Action(Close)); return; }
        }
        cfg = Config.Load(); cfg.KnownHosts[_addr] = fp; cfg.Save(); _fp = fp;
        e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
    }

    void SetFull(bool on)
    {
        if (on == _full) return;
        _full = on;
        if (on) { _prevState = WindowState; _prevBorder = FormBorderStyle; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Normal; WindowState = FormWindowState.Maximized; }
        else { FormBorderStyle = _prevBorder; WindowState = _prevState; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Alt | Keys.Enter)) { SetFull(!_full); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
