using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("PhoneToDesk")]
[assembly: AssemblyProduct("PhoneToDesk")]
[assembly: AssemblyVersion("1.0.1.0")]

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);

    internal static void FocusWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
        SetForegroundWindow(hwnd);
    }

    [STAThread]
    static void Main()
    {
        bool first;
        using (var gate = new Mutex(true, @"Local\PhoneToDesk.Receiver.Panel", out first))
        {
            if (!first)
            {
                FocusWindow(FindWindow(null, "PhoneToDesk"));
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ReceiverWindow());
        }
    }
}

internal sealed class ReceiverWindow : Form
{
    static readonly Color Ink = Color.FromArgb(23, 35, 56);
    static readonly Color Muted = Color.FromArgb(84, 103, 130);
    static readonly Color Blue = Color.FromArgb(29, 87, 215);
    static readonly Color Green = Color.FromArgb(3, 116, 91);
    readonly Receiver receiver = new Receiver();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1400 };
    readonly Label heading, hint, device, code, foot;
    readonly Button reveal, action;
    bool visibleCode;

    readonly float scale;
    Task startup;
    bool closing, exitReady;
    DateTime started;

    [DllImport("user32.dll")]
    static extern uint GetDpiForSystem();

    internal ReceiverWindow() : this((int)GetDpiForSystem())
    {
        Shown += async delegate { await StartReceiver(); };
        FormClosing += CloseReceiver;
    }

    // Use the same scale for control bounds, fonts and the painted logo.
    int Px(int value) { return (int)Math.Round(value * scale); }
    Rectangle Box(int x, int y, int w, int h) { return new Rectangle(Px(x), Px(y), Px(w), Px(h)); }
    Font UiFont(float points, bool bold)
    {
        return new Font("Microsoft YaHei UI", points * scale * 96f / 72f,
                        bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }

    internal ReceiverWindow(int dpi)
    {
        scale = dpi / 96f;
        Text = "PhoneToDesk";
        Icon = Icon.ExtractAssociatedIcon(typeof(ReceiverWindow).Assembly.Location);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(Px(454), Px(342));
        BackColor = Color.White;
        DoubleBuffered = true;
        heading = Caption("正在启动接收器", 88, 22, 335, 32, 15, Ink, true);
        hint = Caption("正在校验本机投屏组件…", 90, 55, 346, 23, 9, Muted, false);
        var box = new Panel { Bounds = Box(26, 100, 402, 96), BackColor = Color.FromArgb(241, 246, 253) };
        Controls.Add(box);
        box.Controls.Add(Caption("屏幕镜像设备", 16, 11, 140, 24, 9, Muted, false));
        box.Controls.Add(Caption("配对码", 238, 11, 120, 24, 9, Muted, false));
        device = Caption("—", 14, 36, 218, 40, 14, Ink, true);
        code = Caption("••••", 236, 36, 82, 40, 14, Ink, true);
        reveal = MakeButton("显示", 320, 39, 66, 34, Blue, box.BackColor);
        reveal.Enabled = false;
        reveal.Click += delegate { visibleCode = !visibleCode; UpdateCode(); };
        box.Controls.AddRange(new Control[] { device, code, reveal });
        foot = Caption("请让 iPhone 与电脑连接同一局域网。", 26, 207, 406, 48, 10, Muted, false);
        action = MakeButton("正在启动…", 26, 270, 244, 46, Color.White, Blue);
        action.Enabled = false;
        action.Click += async delegate {
            if (!timer.Enabled) { await StartReceiver(); return; }
            if (!receiver.Running) { Stopped(); return; }
            receiver.Engine.Refresh();
            Program.FocusWindow(receiver.Engine.MainWindowHandle);
        };
        var dismiss = MakeButton("退出程序", 282, 270, 146, 46, Ink, Color.FromArgb(235, 240, 248));
        dismiss.Click += delegate { Close(); };
        timer.Tick += delegate { RefreshState(); };
        FormClosed += delegate { timer.Dispose(); };
    }

    Label Caption(string text, int x, int y, int w, int h, float size, Color color, bool bold)
    {
        var label = new Label {
            Text = text, ForeColor = color, Bounds = Box(x, y, w, h),
            Font = UiFont(size, bold),
            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
        };
        Controls.Add(label);
        return label;
    }

    Button MakeButton(string text, int x, int y, int w, int h, Color fg, Color bg)
    {
        var btn = new Button {
            Text = text, Bounds = Box(x, y, w, h),
            FlatStyle = FlatStyle.Flat, ForeColor = fg, BackColor = bg,
            Font = UiFont(10, true), Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        Controls.Add(btn);
        return btn;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(scale, scale);
        using (var bg = new SolidBrush(Color.FromArgb(228, 238, 255)))
        using (var pen = new Pen(Blue, 2.6f))
        using (var fill = new SolidBrush(Blue))
        {
            g.FillEllipse(bg, 26, 24, 52, 52);
            g.DrawLines(pen, new[] {new Point(43,55),new Point(38,55),new Point(38,39),
                                    new Point(66,39),new Point(66,55),new Point(61,55)});
            g.FillPolygon(fill, new[] {new Point(52,49),new Point(42,60),new Point(62,60)});
        }
    }

    void UpdateCode()
    {
        code.Text = visibleCode ? receiver.Pin : "••••";
        reveal.Text = visibleCode ? "隐藏" : "显示";
    }

    async Task StartReceiver()
    {
        if (closing) return;
        action.Enabled = false;
        action.Text = "正在启动…";
        heading.Text = "正在启动接收器";
        hint.Text = "正在校验本机投屏组件…";
        try
        {
            startup = Task.Run(() => receiver.Start());
            await startup;
            if (closing || IsDisposed) return;
            device.Text = receiver.Name;
            reveal.Enabled = true;
            started = DateTime.UtcNow;
            timer.Start();
            RefreshState();
        }
        catch (Exception ex)
        {
            if (closing || IsDisposed) return;
            Stopped();
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    async void CloseReceiver(object sender, FormClosingEventArgs e)
    {
        if (exitReady) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;
        timer.Stop();
        action.Enabled = false;
        heading.Text = "正在退出";
        hint.Text = "正在关闭投屏接收器…";
        // Startup may still be validating the runtime or creating the child process.
        if (startup != null) { try { await startup; } catch { /* Handled in StartReceiver. */ } }
        try
        {
            await Task.Run(() => receiver.Stop());
            exitReady = true;
            BeginInvoke(new Action(Close));
        }
        catch (Exception ex)
        {
            closing = false;
            Stopped();
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void Stopped()
    {
        timer.Stop();
        heading.Text = "接收器未运行";
        hint.Text = "投屏已暂停";
        hint.ForeColor = Muted;
        foot.Text = "点击下方按钮重新启动接收器。";
        action.Text = "启动接收器";
        action.BackColor = Blue;
        action.Enabled = true;
    }

    void RefreshState()
    {
        if (!receiver.Running) { Stopped(); return; }
        bool connected;
        try
        {
            if (!Receiver.Listening())
            {
                heading.Text = "正在启动接收器";
                hint.Text = "正在等待投屏服务就绪…";
                hint.ForeColor = Muted;
                foot.Text = (DateTime.UtcNow - started).TotalSeconds < 12
                    ? "请让 iPhone 与电脑连接同一局域网。"
                    : "接收器仍在启动。请检查是否有 Windows 提示窗口等待处理。";
                action.Enabled = false;
                action.Text = "正在启动…";
                return;
            }
            connected = receiver.Mirroring();
        }
        catch (System.Net.NetworkInformation.NetworkInformationException) { return; }
        heading.Text = connected ? "正在投屏" : "等待 iPhone 连接";
        hint.Text = connected ? "●  已连接    ·    本机画面接口已就绪" : "●  接收器已就绪";
        hint.ForeColor = Green;
        foot.Text = connected ? "最小化可继续投屏。关闭此窗口会断开镜像并退出接收器。" :
            "在同一局域网内，打开 iPhone 控制中心，轻点「屏幕镜像」，选择上方设备。";
        action.Text = connected ? "显示投屏画面" : "等待连接…";
        action.BackColor = connected ? Blue : Color.FromArgb(231, 240, 252);
        action.Enabled = connected;
    }
}
