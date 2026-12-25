// 下班倒计时 · Windows 托盘版
// 默认：周一至周五 08:30–17:30
//   - 上班时间到点自动出现（托盘图标 + 桌面顶部悬浮倒计时条）
//   - 下班时间到点自动退出程序
//   - 非工作日不显示（即使被启动也会立即退出）
// 编译：见仓库根目录 build-windows.ps1（使用系统自带 .NET Framework 4.x 的 csc.exe，C# 5 语法）

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XiabanCountdown
{
    // ───────────────────────── 配置（注册表 HKCU\Software\XiabanCountdown）─────────────────────────

    static class Config
    {
        const string KeyPath = @"Software\XiabanCountdown";
        public const int DefaultStart = 8 * 60 + 30; // 08:30
        public const int DefaultEnd = 17 * 60 + 30;  // 17:30

        public static int GetInt(string name, int def)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                if (k == null) return def;
                object v = k.GetValue(name);
                if (v is int) return (int)v;
                return def;
            }
        }

        public static void SetInt(string name, int value)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                k.SetValue(name, value, RegistryValueKind.DWord);
            }
        }

        public static int StartMin { get { return GetInt("StartMin", DefaultStart); } set { SetInt("StartMin", value); } }
        public static int EndMin { get { return GetInt("EndMin", DefaultEnd); } set { SetInt("EndMin", value); } }
        public static int PosX { get { return GetInt("PosX", -1); } set { SetInt("PosX", value); } }
        public static int PosY { get { return GetInt("PosY", -1); } set { SetInt("PosY", value); } }
    }

    // ───────────────────────── 时间工具 ─────────────────────────

    static class TimeUtil
    {
        public static bool IsWorkday(DateTime d)
        {
            return d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday;
        }

        public static string Hm(int minutes)
        {
            return string.Format("{0:00}:{1:00}", minutes / 60, minutes % 60);
        }

        public static string FmtShort(TimeSpan t)
        {
            int total = (int)Math.Floor(Math.Max(0, t.TotalSeconds));
            return string.Format("{0}:{1:00}:{2:00}", total / 3600, (total % 3600) / 60, total % 60);
        }

        public static string Bar(double p)
        {
            int cells = 10;
            int filled = (int)Math.Round(p * cells);
            if (filled < 0) filled = 0;
            if (filled > cells) filled = cells;
            string s = "";
            for (int i = 0; i < filled; i++) s += "▓";
            for (int i = filled; i < cells; i++) s += "░";
            return s;
        }

        public static string WeekdayName(DateTime d)
        {
            string[] names = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
            return names[(int)d.DayOfWeek];
        }
    }

    // ───────────────────────── 开机自启：注册表 Run 项 + 计划任务（工作日上班时间定时拉起）─────────────────────────

    static class AutoStart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "XiabanCountdown";
        const string TaskName = "XiabanCountdown";

        static string QuotedExe()
        {
            return "\"" + Application.ExecutablePath + "\"";
        }

        public static bool IsEnabled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                if (k != null && k.GetValue(RunName) != null) return true;
            }
            return RunHidden("schtasks.exe", "/Query /TN \"" + TaskName + "\"") == 0;
        }

        public static void Enable(int startMin)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                k.SetValue(RunName, QuotedExe());
            }
            // 计划任务：周一至周五每天 startMin 定时启动
            string st = TimeUtil.Hm(startMin);
            RunHidden("schtasks.exe",
                "/Create /SC WEEKLY /D MON,TUE,WED,THU,FRI /ST " + st +
                " /TN \"" + TaskName + "\" /TR " + QuotedExe() + " /F");
        }

        public static void Disable()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k != null) k.DeleteValue(RunName, false);
            }
            RunHidden("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F");
        }

        static int RunHidden(string file, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(file, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi))
                {
                    p.WaitForExit(5000);
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch
            {
                return -1;
            }
        }
    }

    // ───────────────────────── 桌面顶部悬浮倒计时条（可拖动）─────────────────────────

    class FloatingBar : Form
    {
        Label label;
        Font barFont;
        bool dragging;
        Point dragOffset;

        public FloatingBar(ContextMenuStrip sharedMenu)
        {
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(28, 28, 30);
            Opacity = 0.90;
            StartPosition = FormStartPosition.Manual;
            Cursor = Cursors.SizeAll;
            Height = 36;
            Width = 190;

            barFont = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);

            label = new Label();
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleCenter;
            label.ForeColor = Color.White;
            label.BackColor = Color.Transparent;
            label.Font = barFont;
            label.Cursor = Cursors.SizeAll;
            label.Text = "距下班 0:00:00";
            label.ContextMenuStrip = sharedMenu;
            Controls.Add(label);

            ContextMenuStrip = sharedMenu;

            MouseDown += OnMouseDown;
            MouseMove += OnMouseMove;
            MouseUp += OnMouseUp;
            label.MouseDown += OnMouseDown;
            label.MouseMove += OnMouseMove;
            label.MouseUp += OnMouseUp;
        }

        // 不出现在 Alt+Tab 切换列表
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
        }

        void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath p = new GraphicsPath())
            {
                int r = Height;
                p.AddArc(0, 0, r, r, 90, 180);
                p.AddArc(Width - r, 0, r, r, -90, 180);
                p.CloseFigure();
                Region old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
        }

        public void SetText(string text)
        {
            if (label.Text != text) label.Text = text;
            Size sz = TextRenderer.MeasureText(text, barFont);
            int w = sz.Width + 30;
            if (w < 150) w = 150;
            if (Width != w) Width = w;
        }

        void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top);
            }
        }

        void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            Location = new Point(Cursor.Position.X - dragOffset.X, Cursor.Position.Y - dragOffset.Y);
        }

        void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && dragging)
            {
                dragging = false;
                Config.PosX = Left;
                Config.PosY = Top;
            }
        }
    }

    // ───────────────────────── 调整上下班时间对话框 ─────────────────────────

    class AdjustForm : Form
    {
        public int StartMin;
        public int EndMin;
        DateTimePicker dpStart;
        DateTimePicker dpEnd;

        public AdjustForm(int startMin, int endMin)
        {
            StartMin = startMin;
            EndMin = endMin;

            Text = "调整上下班时间";
            TopMost = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(300, 140);
            Font = new Font("Microsoft YaHei UI", 9F);

            Label l1 = new Label();
            l1.Text = "上班时间";
            l1.Location = new Point(24, 30);
            l1.AutoSize = true;

            Label l2 = new Label();
            l2.Text = "下班时间";
            l2.Location = new Point(24, 70);
            l2.AutoSize = true;

            DateTime baseDay = new DateTime(2000, 1, 1);
            dpStart = new DateTimePicker();
            dpStart.Format = DateTimePickerFormat.Time;
            dpStart.ShowUpDown = true;
            dpStart.Location = new Point(120, 26);
            dpStart.Size = new Size(140, 26);
            dpStart.Value = baseDay.AddMinutes(startMin);

            dpEnd = new DateTimePicker();
            dpEnd.Format = DateTimePickerFormat.Time;
            dpEnd.ShowUpDown = true;
            dpEnd.Location = new Point(120, 66);
            dpEnd.Size = new Size(140, 26);
            dpEnd.Value = baseDay.AddMinutes(endMin);

            Button ok = new Button();
            ok.Text = "保存";
            ok.Location = new Point(100, 104);
            ok.Size = new Size(80, 26);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Location = new Point(190, 104);
            cancel.Size = new Size(80, 26);
            cancel.DialogResult = DialogResult.Cancel;

            AcceptButton = ok;
            CancelButton = cancel;

            ok.Click += (s, e) =>
            {
                int s1 = dpStart.Value.Hour * 60 + dpStart.Value.Minute;
                int e1 = dpEnd.Value.Hour * 60 + dpEnd.Value.Minute;
                if (e1 <= s1)
                {
                    MessageBox.Show(this, "下班时间需要晚于上班时间", "下班倒计时");
                    return;
                }
                StartMin = s1;
                EndMin = e1;
                DialogResult = DialogResult.OK;
            };

            Controls.Add(l1);
            Controls.Add(dpStart);
            Controls.Add(l2);
            Controls.Add(dpEnd);
            Controls.Add(ok);
            Controls.Add(cancel);
        }
    }

    // ───────────────────────── 托盘主逻辑 ─────────────────────────

    class TrayContext : ApplicationContext
    {
        NotifyIcon tray;
        ContextMenuStrip menu;
        System.Windows.Forms.Timer timer;
        FloatingBar bar;
        ToolStripMenuItem miDetail;
        ToolStripMenuItem miPeriod;
        ToolStripMenuItem miAutoStart;
        ToolStripMenuItem[] miPresets;
        int[][] presets = new int[][] {
            new int[] { 8 * 60 + 30, 17 * 60 + 30 },
            new int[] { 9 * 60, 18 * 60 },
            new int[] { 9 * 60, 17 * 60 + 30 },
            new int[] { 8 * 60 + 30, 17 * 60 },
            new int[] { 9 * 60, 18 * 60 + 30 },
            new int[] { 10 * 60, 19 * 60 }
        };
        bool exiting;

        public TrayContext()
        {
            menu = new ContextMenuStrip();

            miDetail = new ToolStripMenuItem("");
            miDetail.Enabled = false;
            menu.Items.Add(miDetail);

            miPeriod = new ToolStripMenuItem("");
            miPeriod.Enabled = false;
            menu.Items.Add(miPeriod);
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem adjust = new ToolStripMenuItem("调整上下班时间…");
            adjust.Click += (s, e) => ShowAdjust();
            menu.Items.Add(adjust);

            ToolStripMenuItem presetRoot = new ToolStripMenuItem("常用时段");
            miPresets = new ToolStripMenuItem[presets.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                int idx = i;
                ToolStripMenuItem it = new ToolStripMenuItem(TimeUtil.Hm(presets[i][0]) + " – " + TimeUtil.Hm(presets[i][1]));
                it.Click += (s, e) => ApplyPreset(idx);
                presetRoot.DropDownItems.Add(it);
                miPresets[i] = it;
            }
            menu.Items.Add(presetRoot);
            menu.Items.Add(new ToolStripSeparator());

            miAutoStart = new ToolStripMenuItem("登录时自动启动");
            miAutoStart.Click += (s, e) => ToggleAutoStart();
            menu.Items.Add(miAutoStart);
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem quit = new ToolStripMenuItem("退出下班倒计时");
            quit.Click += (s, e) => ExitApp();
            menu.Items.Add(quit);

            menu.Opening += (s, e) => UpdateMenuState();

            tray = new NotifyIcon();
            tray.ContextMenuStrip = menu;
            try { tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            if (tray.Icon == null) tray.Icon = SystemIcons.Application;
            tray.Text = "下班倒计时";
            tray.Visible = true;

            bar = new FloatingBar(menu);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int px = Config.PosX;
            int py = Config.PosY;
            if (px < 0 || py < 0)
            {
                px = wa.Right - 230;
                py = wa.Top + 12;
            }
            bar.Location = new Point(px, py);
            bar.Show();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 500;
            timer.Tick += (s, e) => Tick();
            timer.Start();

            Tick();
        }

        void Tick()
        {
            if (exiting) return;

            DateTime now = DateTime.Now;
            if (!TimeUtil.IsWorkday(now)) { ExitApp(); return; }

            int startMin = Config.StartMin;
            int endMin = Config.EndMin;
            DateTime today = now.Date;
            DateTime start = today.AddMinutes(startMin);
            DateTime end = today.AddMinutes(endMin);

            // 到点或已过下班时间 → 自动退出程序
            if (now >= end) { ExitApp(); return; }

            // 还没到上班时间 → 不显示，等待到点
            if (now < start)
            {
                if (bar.Visible) bar.Hide();
                if (tray.Visible) tray.Visible = false;
                return;
            }

            if (!tray.Visible) tray.Visible = true;
            if (!bar.Visible) bar.Show();

            TimeSpan rem = end - now;
            string text = "距下班 " + TimeUtil.FmtShort(rem);
            bar.SetText(text);
            tray.Text = text;

            double total = Math.Max(1, (end - start).TotalSeconds);
            double p = (now - start).TotalSeconds / total;
            if (p < 0) p = 0;
            if (p > 1) p = 1;

            miDetail.Text = "今日进度 " + TimeUtil.Bar(p) + " " + ((int)Math.Round(p * 100)) + "%";
            miPeriod.Text = "工作时段 " + TimeUtil.Hm(startMin) + " – " + TimeUtil.Hm(endMin) + " · " + TimeUtil.WeekdayName(now);

            for (int i = 0; i < presets.Length; i++)
            {
                miPresets[i].Checked = (presets[i][0] == startMin && presets[i][1] == endMin);
            }
        }

        void UpdateMenuState()
        {
            Tick();
            miAutoStart.Checked = AutoStart.IsEnabled();
        }

        void ApplyPreset(int idx)
        {
            Config.StartMin = presets[idx][0];
            Config.EndMin = presets[idx][1];
            if (AutoStart.IsEnabled()) AutoStart.Enable(Config.StartMin);
            Tick();
        }

        void ShowAdjust()
        {
            using (AdjustForm f = new AdjustForm(Config.StartMin, Config.EndMin))
            {
                if (f.ShowDialog() == DialogResult.OK)
                {
                    bool changed = (f.StartMin != Config.StartMin) || (f.EndMin != Config.EndMin);
                    if (!changed) return;
                    Config.StartMin = f.StartMin;
                    Config.EndMin = f.EndMin;
                    if (AutoStart.IsEnabled()) AutoStart.Enable(Config.StartMin);
                    Tick();
                }
            }
        }

        void ToggleAutoStart()
        {
            if (AutoStart.IsEnabled()) AutoStart.Disable();
            else AutoStart.Enable(Config.StartMin);
            miAutoStart.Checked = AutoStart.IsEnabled();
        }

        void ExitApp()
        {
            if (exiting) return;
            exiting = true;
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            bar.Close();
            Application.Exit();
        }
    }

    // ───────────────────────── 入口 ─────────────────────────

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "XiabanCountdown_SingleInstance", out createdNew))
            {
                if (!createdNew) return; // 已有实例在运行

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // 非工作日或不在工作时段：直接退出（由计划任务在上班时间拉起）
                DateTime now = DateTime.Now;
                if (!TimeUtil.IsWorkday(now)) return;
                DateTime today = now.Date;
                if (now < today.AddMinutes(Config.StartMin)) return;
                if (now >= today.AddMinutes(Config.EndMin)) return;

                Application.Run(new TrayContext());
            }
        }
    }
}