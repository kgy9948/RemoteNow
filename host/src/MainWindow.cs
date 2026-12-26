using System.Text.Json;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using static RemoteNow.I18n;

namespace RemoteNow;

/// <summary>RemoteNow 창: 홈(이 PC 에 접속) · 연결(다른 PC 조작) · 기기 · 설정 · 정보. 닫으면 트레이로</summary>
public sealed class MainWindow : Form
{
    public static readonly Color Bg = Color.FromArgb(20, 22, 27), Panel2 = Color.FromArgb(30, 33, 40), Line = Color.FromArgb(48, 52, 62),
        Fg = Color.FromArgb(236, 238, 242), Sub = Color.FromArgb(150, 156, 170), Accent = Color.FromArgb(162, 134, 228), OnAccent = Color.FromArgb(16, 17, 20), Warn = Color.FromArgb(255, 180, 60), Bad = Color.FromArgb(255, 95, 95), Good = Color.FromArgb(70, 200, 130);
    /// <summary>창이 있는 모니터의 배율. 글자는 배율을 따라 커지는데 칸은 그대로라서 150 % 에서 글이 잘렸다</summary>
    static float _dpi = 96; static int D(int v) => (int)Math.Round(v * _dpi / 96);
    static Padding Pad(int l, int t, int r, int b) => new(D(l), D(t), D(r), D(b)); static Padding Pad(int a) => new(D(a));
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetDpiForSystem();
    readonly ICore _core;
    readonly NotifyIcon _tray;
    readonly Panel _nav = new() { Dock = DockStyle.Left, BackColor = Color.FromArgb(16, 17, 21) };
    readonly Panel _body = new() { Dock = DockStyle.Fill, BackColor = Bg, AutoScroll = true };
    readonly Dictionary<string, Button> _navBtns = new();
    string _page = "home";
    bool _exiting, _startHidden;
    readonly System.Windows.Forms.Timer _tick = new() { Interval = 1000 };
    int _lastSessions = -1;
    string _pageStatus;

    public MainWindow(ICore core, bool startHidden)
    {
        NoFlicker.CloakUntilPainted(this);   // 처음 뜰 때 검은 화면 · 반쯤 그린 모습 안 보이게
        _core = core; _startHidden = startHidden;
        DoubleBuffered = true;
        Text = "FarHand"; BackColor = Bg; ForeColor = Fg; Font = new Font(UiFont, 10f);
        try { Icon = new Icon(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")); } catch { }
        _dpi = GetDpiForSystem(); ClientSize = new Size(D(900), D(640)); StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(_body); Controls.Add(_nav); DarkBars(_body);
        BuildNav();
        _tray = new NotifyIcon { Icon = Icon, Text = "FarHand", Visible = true, ContextMenuStrip = new ContextMenuStrip() }; NoFlicker.KeepTrayIcon(_tray);
        _tray.ContextMenuStrip.Items.Add(T("열기"), null, (s, e) => Reveal());
        _tray.ContextMenuStrip.Items.Add(T("새 PIN"), null, (s, e) => { _core.NewPin(); Reveal(); });
        _tray.ContextMenuStrip.Items.Add(T("모든 연결 끊기"), null, (s, e) => _core.Kick(null));
        _tray.ContextMenuStrip.Items.Add("-");
        _tray.ContextMenuStrip.Items.Add(T("끝내기"), null, (s, e) => { _exiting = true; Close(); });
        _tray.DoubleClick += (s, e) => Reveal();
        _core.Changed += () => { try { BeginInvoke(new Action(OnChanged)); } catch { } };
        _tick.Tick += (s, e) => { if (!Visible) return; if (_page == "home") UpdatePinLabel(_core.GetStatus()); else if (_page == "settings") NetLines(_core.GetStatus()); };
        _tick.Start();
        var show = ShowSignal.Create();
        new Thread(() => { while (show.WaitOne()) try { BeginInvoke(new Action(Reveal)); } catch { } }) { IsBackground = true }.Start();
        Show("home");
        NowBoot.Load = () => Config.Load().BootAnim; NowBoot.Save = v => { var c = Config.Load(); c.BootAnim = v; c.Save(); }; NowBoot.Quiet = () => Shot.Mode != null;
        Shown += (s, e) => NowBoot.Play(this);
        Shown += (s, e) => { if (Shot.Mode == null && Config.Load().SetupVersion < SetupVer) BeginInvoke(new Action(FirstRun)); };
    }

    void BuildNav()
    {
        var logo = new Label { Text = "FarHand", Font = new Font(UiFont, 14f, FontStyle.Bold), ForeColor = Fg, AutoSize = false, Height = D(64), Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleCenter };
        var navList = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = Pad(10, 4, 10, 0) };
        foreach (var c in _nav.Controls.Cast<Control>().ToList()) c.Dispose();
        _navBtns.Clear();
        _nav.Width = D(176); _body.Padding = Pad(26, 20, 26, 20);
        var room = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2)).WorkingArea.Size;   // 작은 화면 · 큰 배율에서도 창이 화면 안에
        MinimumSize = new Size(Math.Min(D(760), room.Width), Math.Min(D(520), room.Height)); if (WindowState == FormWindowState.Normal) Size = new Size(Math.Min(Width, room.Width), Math.Min(Height, room.Height));
        foreach (var (id, label) in new[] { ("home", T("이 PC")), ("connect", T("다른 PC 조작")), ("devices", T("기기")), ("settings", T("설정")), ("about", T("정보")) })
        {
            var b = NavButton(id, label);
            b.Click += (s, e) => Show(id);
            _navBtns[id] = b; navList.Controls.Add(b);
        }
        _nav.Controls.Add(navList); _nav.Controls.Add(logo);
    }
    /// <summary>다른 배율의 모니터로 옮기거나 배율을 바꿈: 크기를 다시 정하고 지금 페이지를 다시 만듦</summary>
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        var was = Size; MinimumSize = Size.Empty; base.OnDpiChanged(e);
        _dpi = e.DeviceDpiNew; if (WindowState == FormWindowState.Normal && e.DeviceDpiOld > 0) Bounds = new Rectangle(e.SuggestedRectangle.Location, new Size(was.Width * e.DeviceDpiNew / e.DeviceDpiOld, was.Height * e.DeviceDpiNew / e.DeviceDpiOld));
        NoFlicker.Freeze(this, () => { BuildNav(); ShowCore(_page, true, null); });
    }
    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
    /// <summary>스크롤 막대도 어둡게 (기본은 어두운 화면에서도 흰색)</summary>
    public static void DarkBars(Control c) { void Set() { try { SetWindowTheme(c.Handle, c is ComboBox ? "DarkMode_CFD" : "DarkMode_Explorer", null); } catch { } } c.HandleCreated += (s, e) => Set(); if (c.IsHandleCreated) Set(); }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    public static void DarkTitle(Form f) { int on = 1; try { DwmSetWindowAttribute(f.Handle, 20, ref on, 4); } catch { } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); DarkTitle(this); if (DeviceDpi != (int)_dpi) { _dpi = DeviceDpi; ClientSize = new Size(D(900), D(640)); BuildNav(); if (_flow != null) ShowCore(_page, true, null); } }

    protected override void SetVisibleCore(bool value)
    {
        if (_startHidden && !IsHandleCreated) { _startHidden = false; CreateHandle(); value = false; }
        base.SetVisibleCore(value);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
        _tray.Visible = false;
        base.OnFormClosing(e);
    }

    public void ShowPage(string page) => Show(page);
    public void Exit() { _exiting = true; Close(); }
    public void Reveal() => NoFlicker.ShowSmooth(this, () => { Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); });   // 트레이에서 열 때 깨져 보이지 않게

    void OnChanged()
    {
        var st = _core.GetStatus();
        int n = st.Sessions.Count;
        if (_lastSessions >= 0 && n > _lastSessions)
        {
            var s = st.Sessions.OrderByDescending(x => x.Since).First();
            _tray.ShowBalloonTip(3000, "FarHand", string.Format(T("{0} 이(가) 이 PC 에 연결함 ({1})"), s.Device, s.Ip), ToolTipIcon.Info);
        }
        _lastSessions = n;
        _tray.Text = n > 0 ? string.Format(T("FarHand · {0}대 연결 중"), n) : "FarHand";
        if (Visible && !_busy && PageStatus(_page, st) != _pageStatus)
            Show(_page, keepScroll: true, status: st);
        else if (Visible && _page == "home")
            UpdatePinLabel(st);
    }

    // ── 공통 UI 조각 ──
    static Button NavButton(string page, string text)
    {
        var b = new Button { Text = $"  {text}", Width = D(154), Height = D(40), FlatStyle = FlatStyle.Flat, ForeColor = Fg, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Padding = Pad(30, 0, 0, 0), Font = new Font(UiFont, 10.5f), Cursor = Cursors.Hand, Margin = Pad(0, 2, 0, 2) };
        b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = Panel2;
        b.Paint += (s, e) => DrawNavIcon(e.Graphics, page, b.ForeColor, (int)_dpi, b.Height);
        return b;
    }

    static string UiFont => English ? "Segoe UI" : "Malgun Gothic";

    static string PageStatus(string page, Status status) => page switch
    {
        "home" => JsonSerializer.Serialize(new
        {
            status.Mode, status.Error, status.Version, HasFfmpeg = !string.IsNullOrEmpty(status.Ffmpeg),
            status.Addresses, status.Port, status.Fingerprint, status.Sessions, status.Watches
        }),
        "devices" => JsonSerializer.Serialize(status.Devices),
        _ => null
    };

    static void DrawNavIcon(Graphics graphics, string page, Color color, int dpi, int height)
    {
        var state = graphics.Save();
        float scale = dpi / 96f;
        graphics.TranslateTransform(13 * scale, (height - 18 * scale) / 2);
        graphics.ScaleTransform(scale, scale);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, 1.4f);
        switch (page)
        {
            case "home":
                graphics.DrawRectangle(pen, 1, 2, 16, 11);
                graphics.DrawLine(pen, 9, 13, 9, 16);
                graphics.DrawLine(pen, 5, 16, 13, 16);
                break;
            case "connect":
                graphics.DrawLine(pen, 2, 15, 15, 2);
                graphics.DrawLine(pen, 9, 2, 15, 2);
                graphics.DrawLine(pen, 15, 2, 15, 8);
                break;
            case "devices":
                graphics.DrawRectangle(pen, 5, 1, 8, 16);
                graphics.DrawLine(pen, 8, 14, 10, 14);
                break;
            case "settings":
                for (int y = 4; y <= 14; y += 5)
                {
                    int x = y == 9 ? 12 : 6;
                    graphics.DrawLine(pen, 2, y, x - 2, y);
                    graphics.DrawLine(pen, x + 2, y, 16, y);
                    graphics.DrawEllipse(pen, x - 2, y - 2, 4, 4);
                }
                break;
            default:
                graphics.DrawEllipse(pen, 1, 1, 16, 16);
                graphics.DrawLine(pen, 9, 8, 9, 13);
                graphics.DrawEllipse(pen, 8.5f, 4.5f, 1, 1);
                break;
        }
        graphics.Restore(state);
    }

    FlowLayoutPanel _flow;
    Label H(string t) { var l = new Label { Text = t, Font = new Font(UiFont, 15f), AutoSize = true, ForeColor = Fg, Margin = Pad(0, 0, 0, 10) }; _flow.Controls.Add(l); return l; }
    Label Sec(string t) { var l = new Label { Text = t, Font = new Font(UiFont, 11f), AutoSize = true, ForeColor = Fg, Margin = Pad(0, 16, 0, 6) }; _flow.Controls.Add(l); return l; }
    Label P(string t, Color? c = null, float size = 9.5f, int indent = 0)
    {
        var l = new Label { Text = t, AutoSize = true, MaximumSize = new Size(Math.Max(D(300), _body.ClientSize.Width - D(70 + indent)), 0), ForeColor = c ?? Sub, Font = new Font(UiFont, size), Margin = Pad(indent, 2, 0, 2) };
        _flow.Controls.Add(l); return l;
    }
    public static Button Btn(string t, EventHandler click, bool primary = false)
    {
        var b = new Button { Text = t, AutoSize = true, Height = D(34), FlatStyle = FlatStyle.Flat, ForeColor = primary ? OnAccent : Fg, BackColor = primary ? Accent : Panel2, Cursor = Cursors.Hand, Padding = Pad(10, 2, 10, 2), Margin = Pad(0, 4, 8, 4) };
        b.FlatAppearance.BorderColor = primary ? Accent : Line; b.Click += click; return b;
    }
    /// <summary>다른 앱이 클립보드를 쥐고 있으면 조금 기다리고, 됐는지 단추에 보여 줌</summary>
    static async void Copy(Button b, string text)
    {
        string was = b.Text, now = T("복사하지 못함");
        try { Clipboard.SetDataObject(text, true, 10, 80); now = T("복사됨"); } catch { }
        b.Text = now; await Task.Delay(1500); if (!b.IsDisposed) b.Text = was;
    }
    /// <summary>어두운 드롭다운 (기본 ComboBox 는 닫힌 칸이 흰색으로 그려짐)</summary>
    public static ComboBox Combo(int width)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, BackColor = Panel2, ForeColor = Fg, FlatStyle = FlatStyle.Flat, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = D(22) };
        c.MouseWheel += (s, e) => { if (!c.DroppedDown && e is HandledMouseEventArgs h) h.Handled = true; };   // 페이지를 굴리다가 화질 · 언어가 바뀌지 않게
        DarkBars(c);
        c.DrawItem += (s, e) =>
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using var b = new SolidBrush(sel ? Accent : Panel2);
            e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, c.Items[e.Index].ToString(), c.Font, new Rectangle(e.Bounds.X + D(4), e.Bounds.Y, e.Bounds.Width - D(4), e.Bounds.Height), sel ? Color.White : Fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
        return c;
    }
    FlowLayoutPanel Row(params Control[] cs)
    {
        var r = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Margin = Pad(0, 2, 0, 2), MaximumSize = new Size(Math.Max(D(300), _body.ClientSize.Width - D(60)), 0) };
        r.Controls.AddRange(cs); _flow.Controls.Add(r); return r;
    }
    static Label Inline(string t, Color? c = null, float size = 10f, bool bold = false) => new() { Text = t, AutoSize = true, ForeColor = c ?? Fg, Font = new Font(UiFont, size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = Pad(0, 9, 10, 0) };

    // 그리기를 멈춘 채 페이지를 바꾸거나 새로 고치고 한 번에 그림 (새로 고칠 때 깨져 보이지 않게)
    void Show(string page, bool keepScroll = false, Status status = null) => NoFlicker.Freeze(this, () => ShowCore(page, keepScroll, status));
    void ShowCore(string page, bool keepScroll, Status status)
    {
        var scroll = _body.AutoScrollPosition;
        _page = page;
        status ??= _core.GetStatus();
        _pageStatus = PageStatus(page, status);
        foreach (var kv in _navBtns) kv.Value.BackColor = kv.Key == page ? Panel2 : Color.Transparent;
        _body.SuspendLayout();
        _flow?.Dispose();
        _flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top };
        _body.Controls.Add(_flow);
        switch (page)
        {
            case "home": BuildHome(status); break;
            case "connect": BuildConnect(); break;
            case "devices": BuildDevices(status); break;
            case "settings": BuildSettings(); break;
            default: BuildAbout(); break;
        }
        _body.ResumeLayout();
        if (keepScroll) _body.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
    }

    // ── 홈 ──
    Label _pinLabel, _pinLeft;
    void BuildHome(Status st)
    {
        H(T("이 PC 에 접속"));
        string mode = st.Mode switch { "system" => T("관리자 + 서비스 (SYSTEM) — UAC · 잠금 화면 · 관리자 창까지 조작"), "admin" => T("관리자 권한 — 관리자 창까지 조작 (UAC 화면은 볼 수 없음)"), _ => T("일반 권한 — 관리자 권한 창 · UAC 는 조작할 수 없음") };
        Row(Inline("●", st.Mode == "normal" ? Warn : Good, 10f), Inline(mode, Sub, 9.5f));
        if (!string.IsNullOrEmpty(st.Error)) P(st.PortBusy ? string.Format(T("{0} 번 포트를 다른 프로그램이 쓰고 있어 아직 연결을 받지 못합니다. 그 프로그램이 끝나면 저절로 이어집니다."), st.Port) : st.Error, Bad);
        // PC 를 껐다 켜면: 로그인 화면부터 켜지는지
        bool boot = BootReady();
        Row(Inline("●", boot ? Good : Warn, 10f), Inline(boot ? T("PC 를 켜면 로그인 화면부터 자동으로 실행됩니다 — 원격으로 로그인할 수 있습니다") : T("PC 를 다시 켜면 로그인하기 전까지 원격으로 연결할 수 없습니다"), boot ? Sub : Warn, 9.5f));
        if (!boot && (ServiceSetup.Installed || Config.Load().RunMode == "boottask"))
        {
            P(T("부팅 실행이 등록되어 있지만 지금 돌고 있지 않습니다 (업데이트 · 삭제로 파일이 바뀌었을 수 있음). 다시 등록하세요."), Bad);
            Row(Btn(T("부팅 실행 복구 (UAC)"), (s, e) => { if (!Elevated(ServiceSetup.Installed ? "--install-service" : "--install-boottask")) MessageBox.Show(this, T("서비스를 등록하지 못했습니다 (UAC 를 취소했거나 오류). 로그 폴더의 host.log 를 확인하세요."), "FarHand"); else { WaitAgent(); Restart("--page home"); } }, true));
        }
        else if (!boot) Row(Btn(T("로그인 화면부터 켜기 (UAC)"), (s, e) => ApplyMode("boottask"), true));
        if (st.NoPin) P(T("⚠ PIN 없이 바로 연결이 켜져 있습니다. 같은 Wi-Fi · Tailscale 의 누구든 PIN 없이 이 PC 를 조작할 수 있습니다. (설정 › 보안 에서 끄기)"), Bad);
        if (st.Mode == "system" && !string.IsNullOrEmpty(st.Version) && st.Version != Program.Version)
        {
            P(string.Format(T("서비스는 {0}, 이 앱은 {1} 입니다. 서비스를 이 버전으로 바꾸세요 (UAC 확인)."), st.Version, Program.Version), Warn);
            if (System.Version.TryParse(st.Version, out var sv) && sv < new Version(1, 8, 0))
                P(T("바꾸기 전까지 연결한 기기에서는 1.8.0 의 새 기능 (자리 기억 · 붙여넣기 서랍 · 연결 살펴보기 · 지켜보기 · 내 손짓 · 두 화면) 이 보이지 않거나 일부만 됩니다. 지금까지 쓰던 연결은 그대로 됩니다."));
            Row(Btn(T("서비스 업데이트"), (s, e) => { if (!Elevated(UpdateArg())) MessageBox.Show(this, T("서비스를 등록하지 못했습니다 (UAC 를 취소했거나 오류). 로그 폴더의 host.log 를 확인하세요."), "FarHand"); Show("home", true); }, true));
        }
        if (!string.IsNullOrEmpty(st.Version) && string.IsNullOrEmpty(st.Ffmpeg))
        {
            P(T("화면을 보내려면 FFmpeg 가 필요합니다 (한 번만 받으면 됨, 약 90MB)."), Warn);
            Row(Btn(T("FFmpeg 받기"), async (s, e) => await GetFfmpeg((Button)s), true));
        }
        Sec(T("페어링 PIN"));
        _pinLabel = new Label { Text = Spaced(st.Pin), Font = new Font("Consolas", 34f, FontStyle.Bold), ForeColor = Fg, AutoSize = true, Margin = Pad(0, 0, 18, 0) };
        _pinLeft = Inline("", Sub, 9.5f);
        var r = Row(_pinLabel, _pinLeft, Btn(T("새 PIN"), (s, e) => { _core.NewPin(); Show("home", true); }));
        UpdatePinLabel(st);
        P(T("폰 · 태블릿 앱, 다른 PC 의 FarHand, 또는 웹 브라우저에서 아래 주소로 들어가 PIN 을 넣으면 연결됩니다. PIN 은 10분 동안 한 번만 쓸 수 있습니다."));
        Sec(T("접속 주소"));
        foreach (var a in st.Addresses)
        {
            string url = $"https://{a.Ip}:{st.Port}";
            Row(Inline(url, Fg, 11f, true), Inline(a.Kind == "vpn" ? T("Tailscale · VPN") : T("같은 Wi-Fi · LAN"), Sub, 9f), Btn(T("복사"), (s, e) => Copy((Button)s, url)));
        }
        if (st.Addresses.Count == 0) P(T("네트워크에 연결되어 있지 않습니다."), Warn);
        P(T("브라우저에서 처음 열면 '안전하지 않음' 경고가 나옵니다 (이 PC 가 직접 만든 인증서라서). 아래 지문이 같으면 '고급 → 계속' 을 눌러도 됩니다."));
        Row(Inline(T("인증서 지문"), Sub, 9f), Inline(ShortFp(st.Fingerprint), Fg, 10f, true));
        Sec(string.Format(T("지금 연결된 기기 ({0})"), st.Sessions.Count));
        foreach (var s in st.Sessions)
        {
            var id = s.Id;
            Row(Inline(s.Device, Fg, 10f, true), Inline($"{s.Ip} · {s.Since:HH:mm}", Sub, 9f), Btn(T("끊기"), (o, e) => _core.Kick(id)));
        }
        if (st.Sessions.Count == 0) P(T("없음"));
        if (st.Watches is { Count: > 0 })
        {
            Sec(T("기기가 지켜보는 화면"));
            foreach (var w in st.Watches)
            {
                var id = w.DeviceId;
                Row(Inline(w.Device, Fg, 10f, true), Inline(string.Format(T("화면 한 부분이 {0} 알림 · {1:HH:mm} 부터"), w.Mode == "stop" ? T("멈추면") : T("바뀌면"), w.Since), Sub, 9f), Btn(T("그만"), (o, e) => _core.StopWatch(id)));
            }
            P(T("그 부분만 메모리에서 견주고 그림은 저장하지 않습니다. 기기와 연결이 끊겨도 이어집니다."));
        }
    }

    void UpdatePinLabel(Status st)
    {
        if (_pinLabel == null || _pinLabel.IsDisposed) return;
        var pin = Spaced(st.Pin);
        if (_pinLabel.Text != pin) _pinLabel.Text = pin;
        var left = st.PinExpires - DateTime.Now;
        _pinLeft.Text = left.TotalSeconds > 0 ? string.Format(T("{0}:{1:00} 남음"), (int)left.TotalMinutes, left.Seconds) : T("새로 만드는 중");
    }

    static string Spaced(string pin) => string.IsNullOrEmpty(pin) ? "------" : pin.Length == 6 ? pin[..3] + " " + pin[3..] : pin;
    public static string ShortFp(string fp) => string.IsNullOrEmpty(fp) ? "-" : string.Join(" ", Enumerable.Range(0, 6).Select(i => fp.Substring(i * 4, 4)));

    async Task GetFfmpeg(Button b)
    {
        b.Enabled = false;
        var prog = new Progress<int>(p => b.Text = $"{T("받는 중")} {p}%");
        try
        {
            var exe = await FfmpegDownloader.DownloadAsync(prog); (_core as Core)?.Stream.ResetEncoders();
            // 서비스는 관리자만 쓸 수 있는 폴더의 사본을 쓰므로 한 번 더 등록해 넣어 줌 (UAC)
            if (_core is PipeCore && !Elevated(UpdateArg())) MessageBox.Show(this, T("서비스를 등록하지 못했습니다 (UAC 를 취소했거나 오류). 로그 폴더의 host.log 를 확인하세요."), "FarHand");
            Show("home");
        }
        catch (Exception ex) { b.Enabled = true; b.Text = T("FFmpeg 받기"); MessageBox.Show(this, T("받지 못했습니다: ") + ex.Message, "FarHand"); }
    }

    // ── 다른 PC 조작 (Windows 클라이언트) ──
    void BuildConnect()
    {
        var cfg = Config.Load();
        H(T("다른 PC 조작"));
        P(T("다른 PC 에서 FarHand 가 켜져 있으면 주소(같은 Wi-Fi 의 IP 또는 Tailscale 주소)로 연결합니다. 처음 연결할 때 그 PC 화면의 PIN 을 넣습니다."));
        var box = new TextBox { Width = D(300), BackColor = Panel2, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle, Font = new Font(UiFont, 11f), Margin = Pad(0, 6, 8, 0), PlaceholderText = "192.168.0.10  ·  100.x.y.z  ·  pc-name" };
        Row(box, Btn(T("연결"), (s, e) => Connect(box.Text), true));
        box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connect(box.Text); } };
        Sec(T("저장된 PC"));
        if (cfg.KnownHosts.Count == 0) P(T("없음"));
        else P(T("'깨우기' 는 꺼져 있거나 절전 중인 PC 를 Wake-on-LAN 으로 켭니다 (같은 네트워크 · PC 의 BIOS 와 네트워크 어댑터에서 Wake-on-LAN 이 켜져 있어야 함). 한 번 연결한 PC 에만 보입니다."));
        foreach (var kv in cfg.KnownHosts.ToList())
        {
            var host = kv.Key;
            var r = Row(Inline(host, Fg, 10.5f, true), Btn(T("연결"), (s, e) => Connect(host), true));
            if (cfg.HostMacs.TryGetValue(host, out var macs) && !string.IsNullOrEmpty(macs))
                r.Controls.Add(Btn(T("깨우기"), (s, e) =>
                {
                    var b = (Button)s;
                    int n = 0; try { n = Wol.Send(macs, host.Contains(']') ? host[1..host.IndexOf(']')] : host.Split(':')[0]); } catch { }
                    b.Text = n > 0 ? T("깨우기 신호 보냄") : T("보내지 못함");
                }));
            r.Controls.Add(Btn(T("지우기"), (s, e) => { var c = Config.Load(); c.KnownHosts.Remove(host); c.HostMacs.Remove(host); c.Save(); Show("connect"); }));
        }
        Sec(T("같은 네트워크에서 찾기"));
        var list = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        Row(Btn(T("찾기"), async (s, e) =>
        {
            ((Button)s).Enabled = false; list.Controls.Clear();
            var found = await Discovery.Find();
            ((Button)s).Enabled = true;
            if (found.Count == 0) list.Controls.Add(Inline(T("찾지 못했습니다 (다른 네트워크 · Tailscale 은 주소를 직접 넣으세요)"), Sub, 9.5f));
            foreach (var f in found)
            {
                var addr = f.port == 48300 ? f.ip : $"{f.ip}:{f.port}";
                var rr = new FlowLayoutPanel { AutoSize = true };
                rr.Controls.Add(Inline($"{f.name}", Fg, 10.5f, true)); rr.Controls.Add(Inline(addr, Sub, 9.5f)); rr.Controls.Add(Btn(T("연결"), (o, ev) => Connect(addr), true));
                list.Controls.Add(rr);
            }
        }));
        _flow.Controls.Add(list);
    }

    public void Connect(string addr)
    {
        addr = (addr ?? "").Trim();
        // P2P 연결 코드 · 링크 (…#p2p=코드) 면 그대로 P2P 로
        var pm = System.Text.RegularExpressions.Regex.Match(addr, @"(?:p2p=)?([\w\-]{20,24}\.[\w\-]{40,46})$");
        if (pm.Success) { new ViewerForm("p2p:" + pm.Groups[1].Value).Show(); return; }
        if (addr.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) addr = addr[8..];
        addr = addr.TrimEnd('/');
        if (addr.Length == 0) return;
        if (!addr.Contains(':') || addr.Count(c => c == ':') > 1 && !addr.StartsWith("[")) addr += ":48300";
        var v = new ViewerForm(addr);
        v.Show();
    }

    // ── 기기 ──
    void BuildDevices(Status st)
    {
        H(T("페어링된 기기"));
        P(T("PIN 으로 한 번 연결한 기기는 다시 PIN 없이 연결됩니다. 잃어버렸거나 더 쓰지 않는 기기는 지우세요."));
        foreach (var d in st.Devices.OrderByDescending(x => x.LastSeen))
        {
            var id = d.Id;
            Row(Inline(d.Name, Fg, 10.5f, true), Inline(string.Format(T("마지막 접속 {0:yyyy-MM-dd HH:mm}"), d.LastSeen), Sub, 9f), Btn(T("지우기"), (s, e) => { _core.Forget(id); Show("devices"); }));
        }
        if (st.Devices.Count == 0) P(T("없음"));
    }

    // ── 설정 ──
    Label _upnpLine, _p2pLine;
    /// <summary>설정 페이지의 UPnP · P2P 상태 글: 열어 둔 채로도 바뀜 (예전에는 '여는 중…' 에서 멈춰 있었다)</summary>
    void NetLines(Status st)
    {
        void Put(Label l, string text, bool good) { if (l == null || l.IsDisposed || l.Text == text) return; l.Text = text; l.ForeColor = good ? Good : Warn; }
        Put(_upnpLine, string.IsNullOrEmpty(st.UpnpState) ? T("공유기에 포트를 여는 중…") : st.UpnpState, st.UpnpState != null && st.UpnpState.StartsWith(T("열림")));
        Put(_p2pLine, string.IsNullOrEmpty(st.P2pState) ? T("중계에 연결하는 중…") : st.P2pState, st.P2pState != null && st.P2pState.Contains("P2P"));
    }
    void BuildSettings()
    {
        _upnpLine = _p2pLine = null;
        var cfg = Config.Load();
        var st = _core.GetStatus();
        H(T("설정"));
        Sec(T("실행 방식"));
        P(T("Windows 는 일반 권한 프로그램이 관리자 권한 창이나 UAC(보안 데스크톱)에 입력을 넣는 것을 막습니다. 원격으로 모든 것을 조작하려면 '관리자 + 서비스' 를 고르세요."));
        string cur = Shot.Mode ?? BootKind(cfg) ?? (cfg.RunMode == "admin" ? "admin" : "normal");
        void Mode(string id, string title, string desc)
        {
            var rb = new RadioButton { Text = title, Checked = cur == id, AutoSize = true, ForeColor = Fg, Font = new Font(UiFont, 10f), Margin = Pad(0, 6, 0, 0) };
            rb.CheckedChanged += (s, e) => { if (rb.Checked && cur != id) ApplyMode(id); };
            _flow.Controls.Add(rb);
            P(desc, indent: 20);
        }
        Mode("normal", T("일반"), T("UAC 없이 바로 켜짐. 관리자 권한 창 · UAC 는 조작 불가."));
        Mode("admin", T("관리자"), T("로그온할 때 관리자 권한으로 켜짐 (작업 스케줄러, UAC 창 없음). 관리자 창까지 조작. UAC · 잠금 화면은 안 보임."));
        Mode("service", T("관리자 + 서비스"), T("Windows 서비스(SYSTEM)로 항상 실행. UAC 확인 창 · 잠금 화면 · Ctrl+Alt+Del 까지 조작. 로그인 전에도 연결됨."));
        Mode("boottask", T("관리자 + 작업 스케줄러 (부팅 시 · 잠금 화면부터)"), T("작업 스케줄러에 '컴퓨터를 시작할 때 · SYSTEM' 작업으로 등록. Windows 가 켜지면 로그인 전 잠금 화면부터 자동 실행되어 연결 · 조작됩니다 (서비스 대신 작업 스케줄러를 쓰고 싶을 때)."));
        Row(Inline(T("지금:"), Sub, 9.5f), Inline(st.Mode switch { "system" => T("서비스 (SYSTEM)"), "admin" => T("관리자 권한"), _ => T("일반 권한") }, Fg, 9.5f, true));
        if (st.Mode == "normal" && cur == "admin")
            Row(Btn(T("관리자 권한으로 다시 시작"), (s, e) => RestartElevated(), true));

        Row(Btn(T("처음 설정 다시"), (s, e) => FirstRun()));
        Sec(T("PC 를 켤 때"));
        var bootCb = new CheckBox { Text = T("PC 가 켜지면 로그인 화면부터 자동 실행 (원격 로그인 가능 · UAC 한 번)"), Checked = BootReady(), AutoSize = true, ForeColor = Fg, Font = new Font(UiFont, 10f) };
        bootCb.CheckedChanged += (s, e) =>
        {
            if (bootCb.Checked == BootReady()) return;
            if (bootCb.Checked) ApplyMode("boottask");
            else if (MessageBox.Show(this, T("끄면 PC 를 다시 켰을 때 로그인하기 전까지 원격으로 연결할 수 없습니다. 끌까요? (UAC 확인)"), "FarHand", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK) ApplyMode("admin");
            else bootCb.Checked = true;
        };
        _flow.Controls.Add(bootCb);
        P(T("Windows 가 켜지면 작업 스케줄러(SYSTEM)가 FarHand 를 먼저 실행하고, 로그인 화면이 뜨면 거기에 바로 붙습니다. 폰 · 다른 PC 에서 PC 가 켜진 것을 찾아 연결해 로그인할 수 있습니다. 위 '실행 방식' 의 '관리자 + 작업 스케줄러' 와 같습니다."), indent: 20);

        Sec(T("보안"));
        var noPin = new CheckBox { Text = T("PIN 없이 바로 연결 (같은 Wi-Fi · Tailscale 에서만)"), Checked = st.NoPin, AutoSize = true, ForeColor = st.NoPin ? Bad : Fg, Font = new Font(UiFont, 10f) };
        noPin.CheckedChanged += (s, e) =>
        {
            if (noPin.Checked == _core.GetStatus().NoPin) return;
            if (noPin.Checked && !NoPinWarning()) { noPin.Checked = false; return; }
            _core.SetNoPin(noPin.Checked);
            Show("settings", true);
        };
        _flow.Controls.Add(noPin);
        P(T("켜면 6자리 PIN 을 넣지 않고 바로 연결됩니다. 인터넷(공인 IP)에서 오는 연결은 그래도 PIN 이 필요합니다. 연결된 기기는 '기기' 에 남으니 모르는 기기는 지우세요."), indent: 20);

        Sec(T("인터넷에서 접속 (UPnP)"));
        var upnp = new CheckBox { Text = T("공유기에 포트 자동으로 열기 (UPnP)"), Checked = st.Upnp, AutoSize = true, ForeColor = Fg, Font = new Font(UiFont, 10f) };
        upnp.CheckedChanged += (s, e) =>
        {
            if (upnp.Checked == _core.GetStatus().Upnp) return;
            if (upnp.Checked && !SystemWarning(T("공유기에 포트 자동으로 열기"), string.Format(T("공유기(UPnP)에 TCP {0} 번 포트를 열어, 포트포워딩을 직접 하지 않아도 인터넷 어디서나 이 PC 에 접속할 수 있게 합니다.\n\n· 인터넷의 누구든 이 PC 의 FarHand 접속 화면까지는 닿을 수 있습니다. 연결하려면 그래도 PIN (또는 페어링)이 필요합니다.\n· 'PIN 없이 바로 연결' 은 인터넷 연결에는 적용되지 않습니다.\n· 공유기에서 UPnP 가 꺼져 있거나 통신사가 CGNAT 를 쓰면 열리지 않습니다 (상태에 이유가 나옴).\n\n끄기 · 앱을 끝낼 때 · 앱을 지울 때 공유기에서 포트를 닫습니다."), st.Port), T("이해했고 켭니다"), T("🌐 인터넷에 열기"))) { upnp.Checked = false; return; }
            _core.SetUpnp(upnp.Checked);
            Show("settings", true);
        };
        _flow.Controls.Add(upnp);
        _upnpLine = st.Upnp ? P("", Warn, indent: 20) : null;
        P(T("포트포워딩 없이 밖에서 접속하려면: 이 스위치(공유기가 UPnP 를 지원할 때), Tailscale, 또는 P2P 직접 연결을 쓰세요."), indent: 20);

        Sec(T("P2P 직접 연결 (자체 VPN)"));
        var p2p = new CheckBox { Text = T("포트포워딩 · 서버 없이 인터넷 너머에서 연결 (P2P)"), Checked = st.P2p, AutoSize = true, ForeColor = Fg, Font = new Font(UiFont, 10f) };
        p2p.CheckedChanged += (s, e) =>
        {
            if (p2p.Checked == _core.GetStatus().P2p) return;
            if (p2p.Checked && !SystemWarning(T("P2P 직접 연결"), T("연결 코드를 가진 기기가 인터넷 어디서나 이 PC 에 직접 연결할 수 있게 합니다 (WebRTC · NAT 뚫기).\n\n· 연결 정보만 공개 중계(MQTT: broker.emqx.io · broker.hivemq.com)를 거치고, 연결 코드의 열쇠로 암호화되어 중계는 내용을 볼 수 없습니다. 화면 · 입력은 기기와 PC 가 직접 주고받습니다.\n· 연결 코드를 아는 사람은 이 PC 의 접속 화면까지 닿습니다. 연결하려면 그래도 PIN (또는 페어링)이 필요합니다.\n· 코드가 새어 나갔으면 '새 코드' 를 누르세요 (옛 코드는 바로 못 씀).\n· 양쪽 모두 엄격한 NAT(일부 LTE · 회사망)면 연결되지 않을 수 있습니다."), T("이해했고 켭니다"), T("🌐 P2P 직접 연결"))) { p2p.Checked = false; return; }
            _core.SetP2p(p2p.Checked);
            Show("settings", true);
        };
        _flow.Controls.Add(p2p);
        if (st.P2p && !string.IsNullOrEmpty(st.P2pCode))
        {
            string url = "https://kgy9948.github.io/FarHand/app/#p2p=" + st.P2pCode;
            _p2pLine = P("", Warn, indent: 20);
            P(T("폰 앱은 같은 Wi-Fi 에서 한 번 연결하면 코드를 저장해 두고, 밖에서는 자동으로 P2P 로 붙습니다. 다른 기기 · 브라우저는 아래 QR 을 찍거나 링크를 여세요."), indent: 20);
            try
            {
                using var gen = new QRCoder.QRCodeGenerator();
                var png = new QRCoder.PngByteQRCode(gen.CreateQrCode(url, QRCoder.QRCodeGenerator.ECCLevel.M)).GetGraphic(4, new byte[] { 0, 0, 0 }, new byte[] { 255, 255, 255 });
                var img = Image.FromStream(new MemoryStream(png));
                _flow.Controls.Add(new PictureBox { Image = img, Size = new Size(D(180), D(180)), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, Margin = Pad(20, 6, 0, 6) });
            }
            catch { }
            Row(Btn(T("링크 복사"), (s, e) => Copy((Button)s, url)), Btn(T("코드만 복사"), (s, e) => Copy((Button)s, st.P2pCode)),
                Btn(T("새 코드"), (s, e) => { if (MessageBox.Show(this, T("새 연결 코드를 만들까요? 옛 코드로는 더 이상 연결할 수 없고, 기기들은 같은 Wi-Fi 에서 다시 한 번 연결하거나 새 코드를 넣어야 합니다."), "FarHand", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK) { _core.SetP2p(true, true); Show("settings", true); } }));
        }

        NetLines(st);

        Sec(T("Windows 시작 시"));
        var auto = new CheckBox { Text = T("로그온하면 트레이에서 시작"), Checked = Startup.RunSet || (cur == "admin" && Startup.TaskExists), AutoSize = true, ForeColor = Fg };
        auto.CheckedChanged += (s, e) => { if (cur == "admin") { if (!auto.Checked) ElevatedTask(false); else ElevatedTask(true); } else Startup.SetRun(auto.Checked); };
        _flow.Controls.Add(auto);

        Sec(T("PC 이름"));
        var name = new TextBox { Text = st.Name ?? cfg.HostName, Width = D(260), BackColor = Panel2, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle };
        Row(name, Btn(T("저장"), async (s, e) => { var b = (Button)s; if (string.IsNullOrWhiteSpace(name.Text)) { name.Text = _core.GetStatus().Name; return; } _core.SetName(name.Text); b.Text = T("저장됨"); await Task.Delay(1500); if (!b.IsDisposed) b.Text = T("저장"); }));

        Sec(T("기본 화질"));
        var q = Combo(D(340));
        var presets = new[] { (T("낮음 · 1280 · 30fps · 3Mbps (모바일 데이터)"), 1280, 30, 3000), (T("보통 · 1600 · 60fps · 8Mbps"), 1600, 60, 8000), (T("높음 · 1920 · 60fps · 14Mbps (권장)"), 1920, 60, 14000), (T("최고 · 원본 · 60fps · 30Mbps (유선 · 5GHz)"), 3840, 60, 30000) };
        foreach (var p in presets) q.Items.Add(p.Item1);
        q.SelectedIndex = Math.Max(0, Array.FindIndex(presets, p => p.Item2 == (st.MaxWidth > 0 ? st.MaxWidth : cfg.MaxWidth)));
        q.SelectedIndexChanged += (s, e) => { var p = presets[q.SelectedIndex]; _core.SetQuality(p.Item2, p.Item3, p.Item4); };
        Row(q);
        P(T("기기 쪽 메뉴에서 연결마다 바꿀 수도 있습니다."));

        Sec(T("받은 파일"));
        Row(Inline(Program.DownloadDir(cfg), Fg, 9.5f), Btn(T("열기"), (s, e) => { Directory.CreateDirectory(Program.DownloadDir(cfg)); Process.Start("explorer.exe", Program.DownloadDir(cfg)); }));

        Sec(T("화면 인코더"));
        P(string.IsNullOrEmpty(st.Ffmpeg) ? T("FFmpeg 없음") : $"{st.Encoder} · {st.Ffmpeg}");

        Sec(T("언어"));
        var lang = Combo(D(200));
        lang.Items.AddRange(new object[] { T("자동"), "한국어", "English" });
        lang.SelectedIndex = cfg.Language switch { "ko" => 1, "en" => 2, _ => 0 };
        lang.SelectedIndexChanged += (s, e) => { var c = Config.Load(); c.Language = new[] { "auto", "ko", "en" }[lang.SelectedIndex]; c.Save(); MessageBox.Show(this, T("다시 시작하면 적용됩니다."), "FarHand"); };
        Row(lang);
        var boot = new CheckBox { Text = T("앱을 켤 때 부팅 애니메이션 보기"), Checked = NowBoot.Wanted, AutoSize = true, ForeColor = Fg };
        boot.CheckedChanged += (s, e) => NowBoot.Wanted = boot.Checked;
        Row(boot);
        Row(Btn(T("로그 폴더 열기"), (s, e) => Process.Start("explorer.exe", Config.Dir)));

        // ── 실험실 (기본 꺼짐) ──
        Sec("🧪 " + T("실험실"));
        P(T("실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요."), Warn);
        void Lab(string key, string title, string desc, string confirm = null, string system = null)
        {
            var cb = new CheckBox { Text = "🧪 " + title + (system != null ? "  ⚙" : ""), Checked = st.Labs != null && st.Labs.TryGetValue(key, out var v) && v, AutoSize = true, ForeColor = Fg, Font = new Font(UiFont, 10f), Margin = Pad(0, 6, 0, 0) };
            cb.CheckedChanged += (s, e) =>
            {
                if (cb.Checked && confirm != null && MessageBox.Show(this, confirm, "FarHand", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) { cb.Checked = false; return; }
                if (cb.Checked && system != null && !SystemWarning(title, system)) { cb.Checked = false; return; }
                _core.SetLab(key, cb.Checked);
            };
            _flow.Controls.Add(cb);
            P(desc, indent: 20);
        }
        Lab("lab.lockOnDisconnect", T("원격 연결이 끝나면 PC 잠그기"), T("모든 기기의 연결이 끝나고 5초 안에 다시 붙지 않으면 이 PC 를 잠급니다 (PC 에서 직접 끊은 경우는 빼고)."),
            T("켜면 원격 연결이 끝날 때마다 이 PC 가 잠깁니다. 이 PC 앞에 있는 사람도 다시 로그인해야 합니다. 켤까요?"));
        Lab("lab.idleFrames", T("화면이 그대로면 프레임 보내지 않기"), T("화면이 바뀔 때만 프레임을 보내 데이터 · 전력을 아낍니다. 일부 기기에서 마지막 변화가 늦게 보일 수 있습니다. 새 연결부터 적용."));
        Lab("lab.keepAwake", T("원격 연결 중 PC 절전 · 화면 꺼짐 막기"), T("기기가 조작 중일 때 이 PC 가 절전 모드로 들어가거나 화면이 꺼지지 않게 합니다. 시스템 설정은 바꾸지 않고, 연결이 끝나면 저절로 풀립니다."));
        P(T("⚙ 표시는 Windows 설정을 잠시 바꾸는 기능입니다. 원격 조작 연결이 있을 때만 바꾸고, 바꾸기 전 값을 저장해 두었다가 연결이 모두 끝나면(5초 뒤) · 끄면 · '모두 되돌리기' · 앱을 지울 때 정확히 원래대로 되돌립니다."), Warn);
        Lab("lab.lightVisuals", T("원격 연결 중 Windows 애니메이션 끄기"), T("창 · 메뉴 · 툴팁 애니메이션과 부드러운 스크롤을 꺼서 화면 변화가 줄어 원격 화면이 덜 밀리고 데이터도 덜 씁니다."),
            system: T("바꾸는 값 (SystemParametersInfo, 지금 로그인 세션에만 · 사용자 프로필에는 쓰지 않음):\n· 창 최소화/최대화 애니메이션 (SPI_SETANIMATION)\n· 창 안 애니메이션 (SPI_SETCLIENTAREAANIMATION)\n· 메뉴 · 콤보 상자 · 툴팁 애니메이션, 메뉴 선택 흐리기 (SPI_SETMENUANIMATION · SPI_SETCOMBOBOXANIMATION · SPI_SETTOOLTIPANIMATION · SPI_SETSELECTIONFADE)\n· 목록 부드러운 스크롤 (SPI_SETLISTBOXSMOOTHSCROLLING)\n\n생길 수 있는 문제: 연결 중에는 이 PC 앞에서도 애니메이션이 꺼져 보입니다. 다른 프로그램이 같은 설정을 바꾸면 되돌릴 때 그 변경을 덮어쓸 수 있습니다.\n\n되돌리는 법: 연결이 끝나면 저절로 되돌립니다. 끄기 · 설정 › 실험실 › 모두 되돌리기 · 앱 제거로도 되돌리고, 그래도 남으면 로그아웃하거나 다시 시작하면 원래대로 돌아옵니다."));
        Lab("lab.wifiPerf", T("원격 연결 중 Wi-Fi 절전 끄기"), T("전원 계획의 '무선 어댑터 절전 모드' 를 최대 성능으로 바꿔 Wi-Fi 지연 · 끊김을 줄입니다 (Wi-Fi 로 연결된 PC 에서만 효과)."),
            system: T("바꾸는 값 (지금 쓰는 전원 계획):\n· 무선 어댑터 설정 › 절전 모드 (19cbb8fa-5279-450e-9fac-8a3d5fedd0c1 / 12bbebe6-58d6-4636-95bb-3217ef867c1a)\n· 전원 연결 시 · 배터리 사용 시 둘 다 → 0 (최대 성능)\n\n생길 수 있는 문제: 연결 중에는 노트북 배터리가 조금 더 빨리 닳습니다. 일반 권한에서는 회사 정책 등으로 바꾸지 못할 수 있습니다 (그때는 아무것도 바꾸지 않고 이 설정 화면에 오류를 보여 줌).\n\n되돌리는 법: 연결이 끝나면 바꾸기 전 값으로 저절로 되돌립니다. 끄기 · 설정 › 실험실 › 모두 되돌리기 · 앱 제거로도 되돌립니다. 직접 하려면 제어판 › 전원 옵션 › 고급 전원 관리 옵션 › 무선 어댑터 설정 › 절전 모드."));
        if (st.LabActive is { Count: > 0 }) P(T("지금 바뀌어 있음: ") + string.Join(", ", st.LabActive), Warn, indent: 20);
        if (!string.IsNullOrEmpty(st.LabError)) P(T("마지막 오류: ") + st.LabError, Bad, indent: 20);
        Row(Btn(T("실험실 › 모두 되돌리기"), (s, e) =>
        {
            if (MessageBox.Show(this, T("실험 기능을 모두 끄고, 실험실이 바꿔 둔 Windows 설정을 원래 값으로 되돌릴까요?"), "FarHand", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            _core.RevertLabs();
            var after = _core.GetStatus();
            MessageBox.Show(this, string.IsNullOrEmpty(after.LabError) ? T("모두 되돌렸습니다.") : T("일부를 되돌리지 못했습니다: ") + after.LabError, "FarHand");
            Show("settings", true);
        }));
    }

    /// <summary>로그인 화면부터 켜 두는 부분(서비스 · 부팅 작업)이 꺼졌는지 지켜봄. 켤 때부터 꺼져 있으면 알림으로 알려 주고, 도중에 없어지면 창을 다시 켜서 이 프로세스가 직접 연결을 받게 함</summary>
    public void WatchBoot(Config cfg, bool viaAgent)
    {
        if (Shot.Mode != null) return;
        int gone = 0, back = 0; bool told = false; var t = new System.Windows.Forms.Timer { Interval = 5000 };
        t.Tick += (s, e) =>
        {
            bool up = BootTask.AgentUp || ServiceSetup.Running;
            if (viaAgent)
            {
                gone = up ? 0 : gone + 1; if (gone < 6) return;
                t.Stop(); Log.Write("서비스 쪽이 꺼져서 앱이 직접 연결을 받도록 다시 켬"); Restart(Visible ? "" : "--tray"); return;
            }
            // 서비스 쪽이 (다시) 켜졌으면 포트를 넘겨주고 그쪽을 보여 줌: 둘 다 있으면 서비스는 포트를 얻지 못해 UAC · 잠금 화면을 볼 수 없음
            back = BootTask.AgentUp ? back + 1 : 0;
            if (back >= 2) { t.Stop(); Log.Write("서비스 쪽이 켜져서 연결을 넘겨줌"); Restart(Visible ? "" : "--tray"); return; }
            if (told || !BootParts.Lost(Config.Load(), up)) return;
            told = true; Log.Write("로그인 화면부터 켜 두는 부분이 꺼져 있음");
            _tray.BalloonTipClicked += (a, b) => Reveal();
            _tray.ShowBalloonTip(15000, "FarHand", T("로그인 화면부터 켜 두는 기능이 꺼져 있습니다. 여기를 눌러 다시 켜세요."), ToolTipIcon.Warning);
        };
        t.Start();
    }

    /// <summary>PC 를 켜면 로그인 화면부터 실행되는지 (부팅 작업 또는 서비스)</summary>
    static bool BootReady()
    {
        if (Shot.Mode != null) return true;
        // 등록만 되어 있고 실제로 안 돌면(서비스 exe 가 지워짐 등) 고장으로 본다 → '로그인 화면부터 켜기 (UAC)' 로 다시 등록
        if (ServiceSetup.Installed) return ServiceSetup.Running;
        var c = Config.Load();
        return c.RunMode == "boottask" && BootTask.AgentUp;
    }

    /// <summary>PIN 없이 연결을 켤 때: 위험을 크게 보여 주고 '위험을 알고 켭니다' 를 눌러야 켬</summary>
    bool NoPinWarning() => NoPinWarning1() && MessageBox.Show(this, T("마지막 확인: 정말 PIN 없이 연결을 켤까요?\n\n이 PC 와 같은 망에 있는 모든 기기가 PIN 없이 이 PC 를 조작할 수 있게 됩니다. 믿을 수 있는 집 네트워크에서만 켜세요."),
        "FarHand · " + T("보안 경고 (2/2)"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    bool NoPinWarning1() => SystemWarning(T("PIN 없이 바로 연결"),
        T("⚠ 보안이 크게 약해집니다.\n\n· 같은 Wi-Fi · 같은 공유기 · Tailscale 에 있는 누구든, PIN 없이 이 PC 화면을 보고 마우스 · 키보드를 조작할 수 있습니다.\n· 실행 방식이 '관리자 + 서비스 / 작업 스케줄러' 면 로그인 화면 · UAC · 관리자 창까지 조작할 수 있습니다.\n· 카페 · 학교 · 회사 · 공용 Wi-Fi 에서는 절대 켜지 마세요.\n\n인터넷(공인 IP)에서 오는 연결은 그래도 PIN 이 필요합니다. 연결한 기기는 '기기' 목록에 남고, 언제든 이 스위치를 끄면 다시 PIN 이 필요합니다."),
        T("위험을 알고 계속"), T("🔓 보안 경고 (1/2)"));

    /// <summary>시스템을 바꾸는 실험 기능을 켤 때: 무엇을 바꾸는지 · 문제 · 되돌리는 법을 보여 주고 '이해했고 켭니다' 를 눌러야 켬</summary>
    bool SystemWarning(string title, string body, string okText = null, string head = null)
    {
        using var f = new Form { Text = (head == null ? "🧪 " : "") + title, BackColor = Bg, ForeColor = Fg, Font = new Font(UiFont, 9.5f), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = Pad(18) };
        f.HandleCreated += (s, e) => DarkTitle(f);
        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Location = new Point(D(18), D(14)) };
        flow.Controls.Add(new Label { Text = head ?? T("⚠ 이 기능은 Windows 설정을 바꿉니다"), AutoSize = true, ForeColor = head != null ? Bad : Warn, Font = new Font(UiFont, 11f, FontStyle.Bold), Margin = Pad(0, 0, 0, 10) });
        flow.Controls.Add(new Label { Text = body, AutoSize = true, MaximumSize = new Size(D(560), D(0)), ForeColor = Fg, Margin = Pad(0, 0, 0, 14) });
        var ok = Btn(okText ?? T("이해했고 켭니다"), (s, e) => { }, true); ok.DialogResult = DialogResult.OK;
        var no = Btn(T("취소"), (s, e) => { }); no.DialogResult = DialogResult.Cancel;
        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        row.Controls.AddRange(new Control[] { ok, no });
        flow.Controls.Add(row);
        f.Controls.Add(flow);
        f.AcceptButton = null; f.CancelButton = no;   // Enter 로 실수로 켜지지 않게
        return f.ShowDialog(this) == DialogResult.OK;
    }

    static string BootKind(Config c) => BootParts.Kind(c, ServiceSetup.Installed, BootTask.Exists, BootTask.AgentUp);
    static string UpdateArg() => BootKind(Config.Load()) == "boottask" ? "--install-boottask" : "--install-service";
    bool _busy;
    /// <summary>관리자 권한이 필요한 등록 · 해제. 도는 동안 다른 단추를 누르지 못하게</summary>
    bool Elevated(string arg)
    {
        if (_busy) return false;
        _busy = true; _nav.Enabled = _body.Enabled = false; UseWaitCursor = true;
        try { return ServiceSetup.RunElevated(arg); }
        finally { _busy = false; if (!IsDisposed) { _nav.Enabled = _body.Enabled = true; UseWaitCursor = false; } }
    }

    void ApplyMode(string mode)
    {
        var cfg = Config.Load();
        if (mode == "service" || mode == "boottask")
        {
            string arg = mode == "service" ? "--install-service" : "--install-boottask";
            if (MessageBox.Show(this, T("FarHand 를 Windows 서비스(SYSTEM)로 등록합니다. UAC 확인 창이 한 번 뜹니다.\n\n등록하면 이 PC 를 페어링한 기기는 UAC · 잠금 화면 · 모든 관리자 창까지 조작할 수 있습니다. 믿는 기기만 페어링하세요."), "FarHand", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) { Show("settings"); return; }
            if (!Elevated(arg)) { MessageBox.Show(this, T("서비스를 등록하지 못했습니다 (UAC 를 취소했거나 오류). 로그 폴더의 host.log 를 확인하세요."), "FarHand"); Show("settings"); return; }
            Startup.SetRun(true);
            if (Startup.TaskExists) ElevatedTask(false);
            WaitAgent();
            Restart("--page home");   // 창을 다시 띄움: 알림 영역으로 숨으면 꺼진 것처럼 보임
            return;
        }
        if (BootKind(cfg) != null && !Elevated("--uninstall-service")) { MessageBox.Show(this, T("서비스를 해제하지 못했습니다."), "FarHand"); Show("settings"); return; }
        cfg = Config.Load();
        cfg.RunMode = mode; cfg.Save();
        if (mode == "admin")
        {
            Startup.SetRun(false);
            if (!ElevatedTask(true)) { MessageBox.Show(this, T("관리자 작업을 등록하지 못했습니다 (UAC 를 취소했거나 오류)."), "FarHand"); }
            if (!Native.IsAdmin) RestartElevated(); else Show("settings");
        }
        else
        {
            if (Startup.TaskExists) ElevatedTask(false);
            Startup.SetRun(true);
            Restart("--page settings");
        }
    }

    /// <summary>관리자 작업 만들기 · 지우기 (이미 관리자면 직접, 아니면 UAC)</summary>
    bool ElevatedTask(bool create)
    {
        if (Native.IsAdmin) { if (create) return Startup.CreateTask(); Startup.DeleteTask(); return true; }
        return Elevated(create ? "--create-task" : "--delete-task");
    }

    void RestartElevated()
    {
        if (Startup.TaskExists && Startup.TaskPointsHere())
        {
            ShowOnce.Mark();
            _exiting = true; Close(); Application.ExitThread();
            Startup.RunTask();
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath, $"--wait-pid {Environment.ProcessId}") { UseShellExecute = true, Verb = "runas" });
            _exiting = true; Close();
        }
        catch { MessageBox.Show(this, T("관리자 권한으로 다시 시작하지 못했습니다 (UAC 취소)."), "FarHand"); }
    }

    /// <summary>새로 등록한 서비스 쪽이 연결을 받을 때까지 창을 그대로 둠 (먼저 닫으면 몇 초 동안 앱이 꺼진 것처럼 보임)</summary>
    void WaitAgent()
    {
        Text = "FarHand · " + T("적용하는 중… 창이 잠깐 닫혔다가 다시 열립니다"); UseWaitCursor = true; _flow.Enabled = false;
        for (int i = 0; i < 100 && !BootTask.AgentUp && !ServiceSetup.Running; i++) { Application.DoEvents(); Thread.Sleep(100); }
    }

    void Restart(string args)
    {
        Process.Start(new ProcessStartInfo(Environment.ProcessPath, $"--wait-pid {Environment.ProcessId} {args}".Trim() + FakeWindows.Again) { UseShellExecute = false });
        _exiting = true; Close();
    }

    // ── 정보 ──
    const int SetupVer = 2;
    /// <summary>처음 설정 (처음 켤 때 · 새 기능이 생긴 업데이트 뒤 한 번 · 설정 › 처음 설정 다시): 이름 · PC 를 켤 때 · 밖에서 접속 · 보안 · FFmpeg</summary>
    void FirstRun()
    {
        var st = _core.GetStatus(); var cfg = Config.Load();
        using var f = new Form { Text = T("FarHand 처음 설정"), BackColor = Bg, ForeColor = Fg, Font = new Font(UiFont, 10f), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, ClientSize = new Size(D(620), D(600)), Padding = Pad(22) };
        f.HandleCreated += (s, e) => { DarkTitle(f); };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true }; DarkBars(flow);
        f.Load += (s, e) => { var wa = Screen.FromControl(this).WorkingArea; if (f.Height > wa.Height) f.Height = wa.Height; };
        Label L(string t, Color c, float size = 10f, bool bold = false, int top = 0) => new() { Text = t, AutoSize = true, MaximumSize = new Size(D(560), D(0)), ForeColor = c, Font = new Font(UiFont, size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = Pad(0, top, 0, 4) };
        RadioButton R(string t, bool on) => new() { Text = t, Checked = on, AutoSize = true, MaximumSize = new Size(D(560), D(0)), ForeColor = Fg, Margin = Pad(6, 2, 0, 2) };
        CheckBox C(string t, bool on) => new() { Text = t, Checked = on, AutoSize = true, MaximumSize = new Size(D(560), D(0)), ForeColor = Fg, Margin = Pad(6, 2, 0, 2) };
        flow.Controls.Add(L(T("FarHand 를 어떻게 쓸지 정합니다. 나중에 설정에서 언제든 바꿀 수 있습니다."), Sub));

        flow.Controls.Add(L(T("1. 이 PC 의 이름"), Fg, 11f, true, 12));
        var name = new TextBox { Text = st.Name ?? cfg.HostName, Width = D(300), BackColor = Panel2, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle, Margin = Pad(6, 2, 0, 2) };
        flow.Controls.Add(name);

        flow.Controls.Add(L(T("2. PC 를 켤 때"), Fg, 11f, true, 12));
        bool bootNow = BootReady();
        var rBoot = R(T("로그인 화면부터 자동 실행 — 다시 시작해도 원격으로 로그인 (추천 · UAC 한 번)"), bootNow || cfg.RunMode is "normal" or "");
        var rLogon = R(T("로그인하면 트레이에서 시작"), !bootNow && cfg.RunMode != "normal" && cfg.RunMode != "");
        var rKeep = R(T("지금 방식 그대로"), false);
        if (bootNow) { rBoot.Checked = false; rKeep.Checked = true; rKeep.Text = T("지금 방식 그대로 (로그인 화면부터 실행 중)"); }
        flow.Controls.AddRange(new Control[] { rBoot, rLogon, rKeep });

        flow.Controls.Add(L(T("3. 밖에서 (다른 Wi-Fi · LTE) 접속"), Fg, 11f, true, 12));
        var cP2p = C(T("P2P 직접 연결 — 포트포워딩 · 서버 없이 (추천)"), true);
        var cUpnp = C(T("공유기에 포트 자동으로 열기 (UPnP)"), st.Upnp);
        flow.Controls.AddRange(new Control[] { cP2p, cUpnp });
        flow.Controls.Add(L(T("둘 다 연결하려면 PIN (또는 페어링)이 필요합니다. Tailscale 을 쓰면 아무것도 켜지 않아도 됩니다."), Sub));

        flow.Controls.Add(L(T("4. 보안"), Fg, 11f, true, 12));
        var cNoPin = C(T("같은 Wi-Fi · Tailscale 에서는 PIN 없이 바로 연결 (위험 · 경고 두 번)"), st.NoPin);
        flow.Controls.Add(cNoPin);

        Button ff = null;
        if (string.IsNullOrEmpty(st.Ffmpeg))
        {
            flow.Controls.Add(L(T("5. 화면 보내기 (FFmpeg)"), Fg, 11f, true, 12));
            flow.Controls.Add(L(T("화면을 보내려면 FFmpeg 가 필요합니다 (한 번만 받으면 됨, 약 90MB)."), Warn));
            ff = Btn(T("FFmpeg 받기"), async (s, e) => await GetFfmpeg((Button)s), true); flow.Controls.Add(ff);
        }

        var ok = Btn(T("이대로 시작"), (s, e) => { }, true); ok.DialogResult = DialogResult.OK;
        var later = Btn(T("나중에"), (s, e) => { }); later.DialogResult = DialogResult.Cancel;
        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = Pad(0, 18, 0, 0) };
        row.Controls.AddRange(new Control[] { ok, later });
        flow.Controls.Add(row);
        f.Controls.Add(flow);
        var res = f.ShowDialog(this);
        var c = Config.Load(); c.SetupVersion = SetupVer; c.Save();   // '나중에' 도 다시 묻지 않음 (설정 › 처음 설정 다시)
        if (res != DialogResult.OK) return;

        if (!string.IsNullOrWhiteSpace(name.Text) && name.Text.Trim() != st.Name) _core.SetName(name.Text);
        if (cNoPin.Checked != st.NoPin) { if (!cNoPin.Checked || NoPinWarning()) _core.SetNoPin(cNoPin.Checked); }
        if (cUpnp.Checked != st.Upnp) _core.SetUpnp(cUpnp.Checked);
        if (cP2p.Checked != st.P2p) _core.SetP2p(cP2p.Checked);
        if (rBoot.Checked && !bootNow) { ApplyMode("boottask"); return; }   // UAC · 다시 시작
        if (rLogon.Checked && bootNow) { ApplyMode("normal"); return; }   // 로그인 화면부터 켜 두던 것을 끔 (예전에는 골라도 그대로였음)
        if (rLogon.Checked && !Startup.RunSet) Startup.SetRun(true);
        Show("home", true);
    }

    void BuildAbout()
    {
        H("FarHand " + Program.Version);
        P(T("터치 · 트랙패드 · 제스처로 다루는 원격 데스크톱. 같은 Wi-Fi 나 Tailscale 로 PC 에 직접 연결합니다 (중계 서버 없음)."), Fg);
        P(T("이 앱은 Claude Code (AI) 로 만들었습니다. 소스는 GitHub 에 공개되어 있습니다 (MIT)."));
        Row(Btn("GitHub", (s, e) => Open("https://github.com/kgy9948/FarHand")), Btn(T("웹사이트"), (s, e) => Open("https://kgy9948.github.io/FarHand/")), Btn(T("업데이트 확인"), (s, e) => CheckUpdate()));
        var again = new CheckBox { Text = T("업데이트한 뒤 다시 켜기"), Checked = Config.Load().Relaunch, AutoSize = true, ForeColor = Fg };
        again.CheckedChanged += (s, e) => { var c = Config.Load(); c.Relaunch = again.Checked; c.Save(); if (_core is Core k) k.Cfg.Relaunch = again.Checked; };
        Row(again);
        P(T("끄면 새 버전을 설치만 합니다. 이 PC 에 다시 원격으로 연결하려면 FarHand 를 직접 켜야 합니다."));
        Sec(T("문의 · 후원"));
        Row(Btn(T("버그 리포트"), (s, e) => NamuLabs.SupportCore.ShowBugReport(this, new NamuLabs.SupportInfo
            {
                App = "FarHand", Version = Program.Version, ReportDir = Path.Combine(Config.Dir, "reports"),
                Files = { Path.Combine(Config.Dir, "host.log"), Path.Combine(Program.ServiceDir, "host.log"), Path.Combine(Config.Dir, "config.json") },
                English = I18n.English, Dark = Fg.GetBrightness() > 0.5f, Accent = Accent
            })),
            Btn(T("이메일"), (s, e) => NamuLabs.SupportCore.OpenEmail()), Btn("X", (s, e) => NamuLabs.SupportCore.OpenX()), Btn(T("후원"), (s, e) => NamuLabs.SupportCore.OpenDonate()));
        Sec(T("화면 · 입력 엔진"));
        P(T("화면 스트리밍(FFmpeg · 하드웨어 H.264)과 입력 주입은 TapDeck 에서 가져왔습니다. FFmpeg 는 따로 받습니다 (GPL, BtbN 빌드)."));
    }

    static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

    /// <summary>업데이트 창: 확인 → 달라진 점 → 받기 → 설치 → 다시 열기 (앱 안에서)</summary>
    void CheckUpdate() => NamuLabs.UpdateCore.Show(this, new NamuLabs.UpdateInfo
    {
        App = "FarHand", Version = Program.Version, Portable = Config.IsPortable, English = I18n.English, Dark = Fg.GetBrightness() > 0.5f, Accent = Accent, Font = new Font(UiFont, 9.5f),
        Note = T("설치하는 동안 이 PC 로 들어온 원격 연결이 끊깁니다. FarHand 가 다시 열리면 바로 다시 연결할 수 있고, PIN · 기억한 기기는 그대로입니다. 멀리서 접속 중이라면 권한 창(UAC)이 원격 화면에 보이는지 먼저 확인하세요."),
        Quit = () => { _exiting = true; Close(); Application.ExitThread(); }, Relaunch = Config.Load().Relaunch
    });
}

/// <summary>작업으로 관리자 권한으로 넘길 때, 새 창이 트레이에 숨지 않고 한 번 보이게</summary>
public static class ShowOnce
{
    static string F => Path.Combine(Config.Dir, "show-once");
    public static void Mark() { try { File.WriteAllText(F, DateTime.UtcNow.Ticks.ToString()); } catch { } }
    public static bool Take()
    {
        try
        {
            if (!File.Exists(F)) return false;
            var t = long.Parse(File.ReadAllText(F)); File.Delete(F);
            return (DateTime.UtcNow - new DateTime(t, DateTimeKind.Utc)).TotalSeconds < 30;
        }
        catch { return false; }
    }
}
