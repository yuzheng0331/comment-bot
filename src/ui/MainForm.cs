using System;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Net.Sockets;
using System.Net;
using System.Collections.Generic;

namespace CommentBotUI
{
    public class MainForm : Form
    {
        // ---- 妄想天使主题配色 ----
        static readonly Color Bg = Color.FromArgb(0x0E, 0x0A, 0x1A);
        static readonly Color Card = Color.FromArgb(0x17, 0x11, 0x2B);
        static readonly Color CardHi = Color.FromArgb(0x21, 0x18, 0x3D);
        static readonly Color Accent = Color.FromArgb(0xFF, 0x4D, 0xB8);
        static readonly Color Accent2 = Color.FromArgb(0x38, 0xE8, 0xFF);
        static readonly Color TextC = Color.FromArgb(0xF4, 0xEE, 0xFF);
        static readonly Color Muted = Color.FromArgb(0x9D, 0x8E, 0xC7);

        readonly string ROOT = @"D:\comment-bot";

        ComboBox cbPlatform, cbMode, cbProfile;
        TextBox tbUrl, tbFile, tbLog;
        NumericUpDown numCount, numEvery, numMean;
        Button btnStart, btnStop, btnDoc, btnNew, btnOpen;
        Process proc;
        string logPath;
        System.Windows.Forms.Timer timer;

        public MainForm()
        {
            Text = "妄想天使 · 评论助手";
            Size = new Size(960, 700);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg;
            ForeColor = TextC;
            Font = new Font("Microsoft YaHei", 9.5f);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // 顶部霓虹灯带（粉→紫→青）
            var bar = new Panel();
            bar.Location = new Point(0, 0); bar.Size = new Size(960, 4);
            bar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            bar.Paint += (s, e) =>
            {
                using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(bar.ClientRectangle,
                    Color.FromArgb(0xFF, 0x4D, 0xB8), Color.FromArgb(0x38, 0xE8, 0xFF), 0f))
                {
                    e.Graphics.FillRectangle(br, bar.ClientRectangle);
                }
            };
            Controls.Add(bar);

            var badge = new Label();
            badge.Text = "1ST ANNIVERSARY";
            badge.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
            badge.ForeColor = Accent2;
            badge.BackColor = Color.FromArgb(0x14, 0x26, 0x38);
            badge.AutoSize = false;
            badge.Size = new Size(150, 22);
            badge.TextAlign = ContentAlignment.MiddleCenter;
            badge.Location = new Point(470, 22);
            Controls.Add(badge);

            // Header
            var title = new Label();
            title.Text = "妄想天使 · 评论助手";
            title.Font = new Font("Microsoft YaHei", 18f, FontStyle.Bold);
            title.ForeColor = Accent;
            title.AutoSize = true;
            title.Location = new Point(24, 16);
            Controls.Add(title);

            var sub = new Label();
            sub.Text = "一周年快乐 · 新艾利都的霓虹依旧喧嚣";
            sub.ForeColor = Muted;
            sub.AutoSize = true;
            sub.Location = new Point(26, 58);
            Controls.Add(sub);

            int y = 96;
            // Row 1
            Lbl("平台", 24, y); cbPlatform = Combo(84, y, 150);
            cbPlatform.Items.AddRange(new object[] { "抖音", "小红书" });
            cbPlatform.SelectedIndex = 0;

            Lbl("模式", 250, y); cbMode = Combo(310, y, 250);
            cbMode.Items.AddRange(new object[] { "后台 CDP（快，可多开）", "前台 OS 级键鼠（拟人，推荐）" });
            cbMode.SelectedIndex = 1;

            Lbl("账号", 580, y); cbProfile = Combo(640, y, 160);
            FillProfiles();
            btnNew = Btn("＋ 新账号", 812, y - 2, 110, 28, Accent2);

            // Row 2
            y += 48;
            Lbl("链接", 24, y); tbUrl = Txt(84, y, 640);
            btnOpen = Btn("打开窗口", 812, y - 2, 110, 28, CardHi);

            // Row 3
            y += 48;
            Lbl("文案", 24, y); tbFile = Txt(84, y, 640);
            var btnBrowse = Btn("浏览…", 734, y - 2, 70, 28, CardHi);
            btnBrowse.Click += (s, e) =>
            {
                var dlg = new OpenFileDialog();
                dlg.InitialDirectory = Path.Combine(ROOT, "out");
                dlg.Filter = "文本文件 (*.jsonl;*.txt)|*.jsonl;*.txt|所有文件 (*.*)|*.*";
                if (dlg.ShowDialog() == DialogResult.OK) tbFile.Text = dlg.FileName;
            };

            // Row 4
            y += 48;
            Lbl("条数", 24, y); numCount = Num(84, y, 80); numCount.Maximum = 100000; numCount.Value = 50;
            Lbl("前台 ms/条", 200, y); numEvery = Num(300, y, 80); numEvery.Minimum = 500; numEvery.Maximum = 600000; numEvery.Value = 2800; numEvery.Increment = 200;
            Lbl("后台 秒/条", 420, y); numMean = Num(530, y, 80); numMean.Minimum = 1; numMean.Maximum = 600; numMean.Value = 10;

            // Row 5 buttons
            y += 48;
            btnStart = Btn("开 始", 24, y, 120, 40, Accent);
            btnStart.Font = new Font("Microsoft YaHei", 11f, FontStyle.Bold);
            btnStop = Btn("停 止 (F12)", 160, y, 130, 40, CardHi);
            btnStop.Enabled = false;
            btnDoc = Btn("交接文档", 306, y, 110, 40, CardHi);

            // Log
            y += 56;
            tbLog = new TextBox();
            tbLog.Location = new Point(24, y);
            tbLog.Size = new Size(896, 700 - y - 30);
            tbLog.Multiline = true;
            tbLog.ReadOnly = true;
            tbLog.ScrollBars = ScrollBars.Vertical;
            tbLog.BackColor = Color.FromArgb(0x0A, 0x07, 0x14);
            tbLog.ForeColor = TextC;
            tbLog.BorderStyle = BorderStyle.None;
            tbLog.Font = new Font("Consolas", 9.5f);
            tbLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(tbLog);

            btnStart.Click += OnStart;
            btnStop.Click += OnStop;
            btnDoc.Click += (s, e) => { try { Process.Start("notepad.exe", Path.Combine(ROOT, @"docs\HANDOVER.md")); } catch { } };
            btnNew.Click += OnNewAccount;
            btnOpen.Click += OnOpenWindow;

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 1500;
            timer.Tick += (s, e) => TailLog();
            timer.Start();

            FormClosing += (s, e) => { try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { } };

            Log("评论助手就绪。步骤：平台 → 模式 → 账号 → 粘贴链接 → 选文案 → 填条数 → 开始。");
            Log("前台模式：需先把该账号窗口打开并点开评论面板；程序会自动找输入框，不用填坐标。");
            Log("更多说明：docs\\HANDOVER.md");
        }

        // ---------- 控件工厂 ----------
        void Lbl(string t, int x, int y)
        {
            var l = new Label();
            l.Text = t; l.ForeColor = Muted; l.AutoSize = true; l.Location = new Point(x, y + 5);
            Controls.Add(l);
        }
        ComboBox Combo(int x, int y, int w)
        {
            var c = new ComboBox();
            c.Location = new Point(x, y); c.Size = new Size(w, 28);
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = Card; c.ForeColor = TextC;
            Controls.Add(c); return c;
        }
        TextBox Txt(int x, int y, int w)
        {
            var t = new TextBox();
            t.Location = new Point(x, y); t.Size = new Size(w, 28);
            t.BackColor = Card; t.ForeColor = TextC; t.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(t); return t;
        }
        NumericUpDown Num(int x, int y, int w)
        {
            var n = new NumericUpDown();
            n.Location = new Point(x, y); n.Size = new Size(w, 28);
            n.BackColor = Card; n.ForeColor = TextC; n.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(n); return n;
        }
        Button Btn(string t, int x, int y, int w, int h, Color back)
        {
            var b = new Button();
            b.Text = t; b.Location = new Point(x, y); b.Size = new Size(w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = back;
            b.ForeColor = back == Accent ? Bg : TextC;
            b.Font = new Font("Microsoft YaHei", 9.5f);
            b.Cursor = Cursors.Hand;
            b.FlatAppearance.MouseOverBackColor = back == Accent ? Color.FromArgb(0xFF, 0x6E, 0xC7)
                : (back == Accent2 ? Color.FromArgb(0x1A, 0x37, 0x52) : Color.FromArgb(0x2E, 0x22, 0x54));
            Controls.Add(b); return b;
        }

        // ---------- 业务 ----------
        void FillProfiles()
        {
            cbProfile.Items.Clear();
            if (Directory.Exists(ROOT))
                foreach (var d in Directory.GetDirectories(ROOT, "profile*"))
                    cbProfile.Items.Add(Path.GetFileName(d));
            int i = cbProfile.Items.IndexOf("profile-b");
            if (i >= 0) cbProfile.SelectedIndex = i; else if (cbProfile.Items.Count > 0) cbProfile.SelectedIndex = 0;
        }

        void Log(string s)
        {
            tbLog.AppendText(s + Environment.NewLine);
        }

        void TailLog()
        {
            try
            {
                if (!string.IsNullOrEmpty(logPath) && File.Exists(logPath))
                {
                    var lines = File.ReadAllLines(logPath, Encoding.UTF8);
                    int from = Math.Max(0, lines.Length - 40);
                    tbLog.Text = string.Join(Environment.NewLine, lines, from, lines.Length - from);
                    tbLog.SelectionStart = tbLog.TextLength;
                    tbLog.ScrollToCaret();
                }
            }
            catch { }
        }

        bool PortAlive(int port)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/json/version");
                req.Timeout = 400;
                using (var resp = (HttpWebResponse)req.GetResponse()) return resp.StatusCode == HttpStatusCode.OK;
            }
            catch { return false; }
        }

        bool PortFree(int port)
        {
            try
            {
                var l = new TcpListener(IPAddress.Loopback, port);
                l.Start(); l.Stop(); return true;
            }
            catch { return false; }
        }

        int AutoPort()
        {
            for (int p = 9333; p <= 9360; p++) if (PortAlive(p)) return p;
            for (int p = 9333; p <= 9360; p++) if (PortFree(p)) return p;
            return 9333;
        }

        string ChromeExe()
        {
            string[] cands = {
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
            };
            foreach (var c in cands) if (File.Exists(c)) return c;
            return "chrome.exe";
        }

        void OnNewAccount(object s, EventArgs e)
        {
            string name = Prompt("输入新账号的名字（英文/数字，将创建 profile-<名字>）", "acc1");
            if (string.IsNullOrWhiteSpace(name)) return;
            name = name.Trim();
            foreach (var ch in Path.GetInvalidFileNameChars()) name = name.Replace(ch, '_');
            string dir = Path.Combine(ROOT, "profile-" + name);
            try
            {
                Directory.CreateDirectory(dir);
                string url = cbPlatform.SelectedIndex == 0 ? "https://www.douyin.com/" : "https://www.xiaohongshu.com/";
                Process.Start(ChromeExe(), "--user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check --new-window " + url);
                FillProfiles();
                Log("已创建 " + Path.GetFileName(dir) + " 并打开浏览器，请扫码登录。（一个 profile 只登一个号）");
            }
            catch (Exception ex) { Log("创建失败: " + ex.Message); }
        }

        void OnOpenWindow(object s, EventArgs e)
        {
            if (cbProfile.SelectedItem == null) { Log("请先选账号"); return; }
            string dir = Path.Combine(ROOT, cbProfile.SelectedItem.ToString());
            string url = tbUrl.Text.Trim();
            if (string.IsNullOrEmpty(url)) url = cbPlatform.SelectedIndex == 0 ? "https://www.douyin.com/" : "https://www.xiaohongshu.com/";
            try
            {
                Process.Start(ChromeExe(), "--user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check --new-window " + url);
                Log("已打开普通 Chrome 窗口（无调试端口）:" + dir);
            }
            catch (Exception ex) { Log("打开失败: " + ex.Message); }
        }

        void OnStart(object s, EventArgs e)
        {
            if (proc != null && !proc.HasExited) { Log("已在运行中"); return; }
            if (cbProfile.SelectedItem == null) { Log("请先选账号"); return; }
            string platform = cbPlatform.SelectedIndex == 0 ? "douyin" : "xhs";
            bool front = cbMode.SelectedIndex == 1;
            string profile = cbProfile.SelectedItem.ToString();
            string url = tbUrl.Text.Trim();
            string file = tbFile.Text.Trim();
            int count = (int)numCount.Value;
            if (!front && string.IsNullOrEmpty(url)) { Log("后台模式需要填链接"); return; }
            if (!File.Exists(file)) { Log("文案文件不存在"); return; }

            Directory.CreateDirectory(Path.Combine(ROOT, "out"));
            try { File.Delete(Path.Combine(ROOT, @"out\os-stop.txt")); } catch { }
            logPath = Path.Combine(ROOT, @"out\launcher.log");
            try { File.Delete(logPath); } catch { }

            string inner;
            if (front)
            {
                if (platform == "xhs")
                {
                    inner = "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + ROOT + "\\src\\os-driver.ps1\" -Coords \"" + ROOT + "\\out\\os-coords.json\" -File \"" + file + "\"";
                    Log("小红书前台模式：需要先用 powershell -File src\\os-driver.ps1 -Calibrate 校准坐标");
                }
                else
                {
                    inner = "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + ROOT + "\\src\\os-send-dy.ps1\" -ProfileDir " + profile + " -File \"" + file + "\" -EveryMs " + (int)numEvery.Value + " -VerifyEvery 0";
                    if (count > 0) inner += " -Limit " + count;
                    int port = AutoPort();
                    Log("启动：前台 OS 级 · " + profile + " （输入框由 UIA 自动定位，无需坐标）");
                }
            }
            else
            {
                int port = AutoPort();
                inner = "node src\\send.js --platform " + platform + " --url \"" + url + "\" --port " + port + " --profile \"" + ROOT + "\\" + profile + "\" --file \"" + file + "\" --type-mode keys --burst on --mean-sec " + (int)numMean.Value + " --send";
                if (count > 0) inner += " --limit " + count;
                Log("启动：后台 CDP · " + profile + " · 端口 " + port + "（自动）");
            }

            string cmd = "Set-Location '" + ROOT + "'; & " + inner + " *> '" + logPath + "'";
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + cmd.Replace("\"", "\\\"") + "\"");
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            proc = Process.Start(psi);
            btnStart.Enabled = false;
            btnStop.Enabled = true;
        }

        void OnStop(object s, EventArgs e)
        {
            try { File.WriteAllText(Path.Combine(ROOT, @"out\os-stop.txt"), "stop"); } catch { }
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
            Log("已停止");
            btnStart.Enabled = true;
            btnStop.Enabled = false;
        }

        string Prompt(string text, string def)
        {
            var f = new Form();
            f.Text = "新账号"; f.Size = new Size(420, 160); f.StartPosition = FormStartPosition.CenterParent;
            f.BackColor = Bg; f.ForeColor = TextC; f.Font = Font;
            var l = new Label(); l.Text = text; l.AutoSize = true; l.Location = new Point(16, 16); l.ForeColor = Muted;
            var t = new TextBox(); t.Text = def; t.Location = new Point(16, 44); t.Size = new Size(380, 26);
            t.BackColor = Card; t.ForeColor = TextC;
            var ok = new Button(); ok.Text = "确定"; ok.Location = new Point(220, 84); ok.Size = new Size(80, 28);
            ok.BackColor = Accent; ok.ForeColor = Bg; ok.FlatStyle = FlatStyle.Flat;
            var cancel = new Button(); cancel.Text = "取消"; cancel.Location = new Point(310, 84); cancel.Size = new Size(80, 28);
            cancel.BackColor = CardHi; cancel.ForeColor = TextC; cancel.FlatStyle = FlatStyle.Flat;
            f.Controls.AddRange(new Control[] { l, t, ok, cancel });
            ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; };
            cancel.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; };
            return f.ShowDialog(this) == DialogResult.OK ? t.Text : null;
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
