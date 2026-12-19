using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CommentBotUI
{
    public class MainForm : Form
    {
        // ============================================================
        // 配色方案：《绝区零》「妄想天使」一周年（深紫 / 霓虹粉 / 冰青）
        // ============================================================
        internal static readonly Color BgWindow       = Color.FromArgb(0x0C, 0x08, 0x17);
        internal static readonly Color BgCardTop      = Color.FromArgb(0x19, 0x13, 0x30);
        internal static readonly Color BgCardBottom   = Color.FromArgb(0x13, 0x0E, 0x25);
        internal static readonly Color BgEnvTop       = Color.FromArgb(0x14, 0x10, 0x28);
        internal static readonly Color BgEnvBottom    = Color.FromArgb(0x10, 0x0C, 0x20);
        internal static readonly Color BgInput        = Color.FromArgb(0x0E, 0x0A, 0x1D);
        internal static readonly Color BgInputHover   = Color.FromArgb(0x13, 0x0E, 0x27);
        internal static readonly Color BgLog          = Color.FromArgb(0x08, 0x06, 0x12);

        internal static readonly Color BorderSubtle   = Color.FromArgb(0x2D, 0x23, 0x50);
        internal static readonly Color BorderInput    = Color.FromArgb(0x32, 0x27, 0x58);
        internal static readonly Color BorderHover    = Color.FromArgb(0x5B, 0x47, 0x98);
        internal static readonly Color DividerLine    = Color.FromArgb(0x27, 0x1E, 0x46);

        internal static readonly Color AccentPink     = Color.FromArgb(0xFF, 0x4D, 0xB8);
        internal static readonly Color AccentMagenta  = Color.FromArgb(0xD9, 0x42, 0xEC);
        internal static readonly Color AccentViolet   = Color.FromArgb(0x9D, 0x6B, 0xFF);
        internal static readonly Color AccentCyan     = Color.FromArgb(0x38, 0xE8, 0xFF);
        internal static readonly Color AccentMint     = Color.FromArgb(0x2E, 0xE6, 0xA6);
        internal static readonly Color AccentCrimson  = Color.FromArgb(0xFF, 0x4D, 0x6D);

        internal static readonly Color TextPrimary    = Color.FromArgb(0xF4, 0xEE, 0xFF);
        internal static readonly Color TextSecondary  = Color.FromArgb(0xA4, 0x95, 0xCE);
        internal static readonly Color TextMuted      = Color.FromArgb(0x70, 0x63, 0x98);
        internal static readonly Color TextLog        = Color.FromArgb(0xD8, 0xE6, 0xFF);
        internal static readonly Color TextOnNeon     = Color.FromArgb(0x13, 0x08, 0x20);

        internal static readonly Color ComboSelectBg  = Color.FromArgb(0x2E, 0x1E, 0x58);
        internal static readonly Color BadgeBg        = Color.FromArgb(0x11, 0x25, 0x38);
        internal static readonly Color BadgeBorder    = Color.FromArgb(0x2A, 0x7A, 0x99);
        internal static readonly Color StatusBg       = Color.FromArgb(0x18, 0x12, 0x2E);

        // ============================================================
        // Win32 深色标题栏 & 深色滚动条（Win10/11 优雅增强，失败自动忽略）
        // ============================================================
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        internal static void ApplyDarkTitleBar(IntPtr handle)
        {
            try
            {
                int useDark = 1;
                if (DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, 19, ref useDark, sizeof(int));
                }
            }
            catch { }
        }

        internal static void ApplyDarkScrollbar(IntPtr handle)
        {
            try
            {
                SetWindowTheme(handle, "DarkMode_Explorer", null);
            }
            catch { }
        }

        // ============================================================
        // 业务字段
        // ============================================================
        private readonly string ROOT = @"D:\comment-bot";

        private readonly Font fontTitle;
        private readonly Font fontSubtitle;
        private readonly Font fontSection;
        private readonly Font fontBase;
        private readonly Font fontLabel;
        private readonly Font fontButton;
        private readonly Font fontButtonBold;
        private readonly Font fontBadge;
        private readonly Font fontKeycap;
        private readonly Font fontMono;

        private StatusPill statusPill;
        private EnvStatusStrip envStrip;
        private NeonButton btnInstallNode;

        private DarkComboBox cbPlatform;
        private DarkComboBox cbMode;
        private DarkComboBox cbProfile;
        private NeonButton btnNew;

        private DarkTextBox tbUrl;
        private NeonButton btnOpen;
        private DarkTextBox tbFile;
        private NeonButton btnDoubao;
        private NeonButton btnBrowse;

        private DarkNumericBox numCount;
        private DarkNumericBox numEvery;
        private DarkNumericBox numMean;

        private NeonButton btnStart;
        private NeonButton btnStop;
        private NeonButton btnDoc;

        private TextBox tbLog;
        private ToolTip tip;

        private Process proc;
        private Process nodeInstallProc;
        private string logPath;
        private string lastLogSnapshot;
        private string detectedNodePath;
        private bool nodeInSystemPath;
        private System.Windows.Forms.Timer timer;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        void ApplyDpiScale()
        {
            try
            {
                using (var g = CreateGraphics())
                {
                    float s = g.DpiX / 96f;
                    if (s > 1.02f)
                    {
                        SuspendLayout();
                        Scale(new SizeF(s, s));
                        ClientSize = new Size((int)Math.Round(900 * s), (int)Math.Round(640 * s));
                        ResumeLayout(true);
                    }
                }
            }
            catch { }
        }

        public MainForm()
        {
            fontTitle      = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold);
            fontSubtitle   = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Regular);
            fontSection    = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Bold);
            fontBase       = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);
            fontLabel      = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
            fontButton     = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            fontButtonBold = new Font("Microsoft YaHei UI", 10.25f, FontStyle.Bold);
            fontBadge      = new Font("Bahnschrift", 8f, FontStyle.Bold);
            fontKeycap     = new Font("Bahnschrift", 8f, FontStyle.Bold);
            fontMono       = new Font("Consolas", 9.25f, FontStyle.Regular);

            tip = new ToolTip();
            tip.AutoPopDelay = 8000;
            tip.InitialDelay = 300;

            InitializeWindow();
            BuildHeader();
            BuildEnvBar();
            BuildConfigCard();
            BuildTaskCard();
            BuildActionBar();
            BuildLogCard();
            WireEvents();
            ApplyDpiScale();

            Log("评论助手就绪。步骤：平台 → 模式 → 账号 → 粘贴链接 → 选文案 → 填条数 → 开始。");
            Log("前台模式：需先把该账号窗口打开并点开评论面板；程序会自动找输入框，不用填坐标。");
            Log("更多说明：docs\\HANDOVER.md");
        }

        // ============================================================
        // 1. 窗体初始化（900×640 客户区）
        // ============================================================
        private void InitializeWindow()
        {
            Text = "妄想天使 · 评论助手";
            ClientSize = new Size(900, 640);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = fontBase;
            DoubleBuffered = true;
            KeyPreview = true;

            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            HandleCreated += delegate { ApplyDarkTitleBar(Handle); };
            Shown += delegate { CheckNodeAsync(); };
            Paint += OnFormPaint;
            KeyDown += OnFormKeyDown;
        }

        // ============================================================
        // 2. 顶部舞台栏（y = 0 ~ 68）
        // ============================================================
        private void BuildHeader()
        {
            // 标题由 Label 呈现（ClearType 锐利清晰），左侧留空给 OnFormPaint 绘制的霓虹星芒
            Label lblTitle = new Label();
            lblTitle.Text = "妄想天使 · 评论助手";
            lblTitle.Font = fontTitle;
            lblTitle.ForeColor = AccentPink;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(46, 15);
            Controls.Add(lblTitle);

            // 一周年胶囊徽章（紧贴主标题右侧）
            AnniversaryBadge badge = new AnniversaryBadge();
            badge.Text = "1ST ANNIVERSARY";
            badge.Font = fontBadge;
            badge.Location = new Point(lblTitle.Left + lblTitle.PreferredWidth + 12, 20);
            badge.Size = new Size(128, 22);
            Controls.Add(badge);

            // 副标题
            Label lblSub = new Label();
            lblSub.Text = "《绝区零》一周年特别版  ·  新艾利都的霓虹依旧喧嚣";
            lblSub.Font = fontSubtitle;
            lblSub.ForeColor = TextSecondary;
            lblSub.BackColor = Color.Transparent;
            lblSub.AutoSize = true;
            lblSub.Location = new Point(48, 47);
            Controls.Add(lblSub);

            // 右上角运行状态胶囊（右边缘 876 与下方卡片严格对齐）
            statusPill = new StatusPill();
            statusPill.Font = fontSection;
            statusPill.Location = new Point(730, 20);
            statusPill.Size = new Size(146, 28);
            statusPill.SetState("就绪 · 等待启动", AccentCyan);
            Controls.Add(statusPill);
        }

        // ============================================================
        // 3. 新增：运行环境状态行（Node.js 状态 + 「安装 Node」按钮）
        // ============================================================
        private void BuildEnvBar()
        {
            envStrip = new EnvStatusStrip();
            envStrip.Location = new Point(24, 72);
            envStrip.Size = new Size(852, 40);
            envStrip.Font = fontBase;
            envStrip.SetStatus("正在检测 Node.js 环境…", AccentCyan);
            Controls.Add(envStrip);

            btnInstallNode = new NeonButton();
            btnInstallNode.Text = "安装 Node";
            btnInstallNode.Font = fontButton;
            btnInstallNode.Style = NeonButtonStyle.CyanAccent;
            btnInstallNode.Location = new Point(736, 6);
            btnInstallNode.Size = new Size(100, 28);
            btnInstallNode.Click += OnInstallNode;
            envStrip.Controls.Add(btnInstallNode);
        }

        // ============================================================
        // 4. 卡片 01：基础配置（平台 / 模式 / 账号 + 新账号）
        // ============================================================
        private void BuildConfigCard()
        {
            RoundedCardPanel card = new RoundedCardPanel();
            card.Location = new Point(24, 122);
            card.Size = new Size(852, 88);
            card.AccentColor = AccentCyan;
            card.SectionTitle = "01  基础配置";
            card.SectionFont = fontSection;
            Controls.Add(card);

            // 平台
            card.Controls.Add(CreateFieldLabel("平台", 16, 29, 136));
            cbPlatform = new DarkComboBox();
            cbPlatform.Location = new Point(16, 48);
            cbPlatform.Size = new Size(136, 30);
            cbPlatform.Font = fontBase;
            cbPlatform.Items.AddRange(new object[] { "抖音", "小红书" });
            cbPlatform.SelectedIndex = 0;
            card.Controls.Add(cbPlatform);

            // 运行模式
            card.Controls.Add(CreateFieldLabel("运行模式", 166, 29, 288));
            cbMode = new DarkComboBox();
            cbMode.Location = new Point(166, 48);
            cbMode.Size = new Size(288, 30);
            cbMode.Font = fontBase;
            cbMode.Items.AddRange(new object[] { "后台 CDP（快，可多开）", "前台 OS 级键鼠（拟人，推荐）" });
            cbMode.SelectedIndex = 1;
            card.Controls.Add(cbMode);

            // 账号（profile 目录）
            card.Controls.Add(CreateFieldLabel("账号（profile 目录）", 468, 29, 258));
            cbProfile = new DarkComboBox();
            cbProfile.Location = new Point(468, 48);
            cbProfile.Size = new Size(258, 30);
            cbProfile.Font = fontBase;
            card.Controls.Add(cbProfile);
            FillProfiles();

            // ＋ 新账号
            btnNew = new NeonButton();
            btnNew.Text = "＋ 新账号";
            btnNew.Font = fontButton;
            btnNew.Style = NeonButtonStyle.CyanAccent;
            btnNew.Location = new Point(736, 48);
            btnNew.Size = new Size(100, 30);
            card.Controls.Add(btnNew);
        }

        // ============================================================
        // 5. 卡片 02：任务目标与节奏（链接+打开窗口 / 文案+浏览 / 三数字框）
        // ============================================================
        private void BuildTaskCard()
        {
            RoundedCardPanel card = new RoundedCardPanel();
            card.Location = new Point(24, 220);
            card.Size = new Size(852, 160);
            card.AccentColor = AccentPink;
            card.SectionTitle = "02  任务目标与节奏";
            card.SectionFont = fontSection;
            card.HasDivider = true;
            card.DividerY = 110;
            Controls.Add(card);

            // Row 1: 链接 + 打开窗口
            card.Controls.Add(CreateRowLabel("目标链接", 16, 38, 76));
            tbUrl = new DarkTextBox();
            tbUrl.Location = new Point(98, 33);
            tbUrl.Size = new Size(628, 30);
            tbUrl.Font = fontBase;
            tbUrl.Placeholder = "粘贴抖音视频或小红书笔记链接（前台模式可留空）";
            card.Controls.Add(tbUrl);

            btnOpen = new NeonButton();
            btnOpen.Text = "打开窗口";
            btnOpen.Font = fontButton;
            btnOpen.Style = NeonButtonStyle.GhostViolet;
            btnOpen.Location = new Point(736, 33);
            btnOpen.Size = new Size(100, 30);
            card.Controls.Add(btnOpen);

            // Row 2: 文案文件 + 浏览…
            card.Controls.Add(CreateRowLabel("文案文件", 16, 76, 76));
            tbFile = new DarkTextBox();
            tbFile.Location = new Point(98, 71);
            tbFile.Size = new Size(470, 30);
            tbFile.Font = fontBase;
            tbFile.Placeholder = "选择评论话术文件（.jsonl / .txt）…";
            card.Controls.Add(tbFile);

            btnBrowse = new NeonButton();
            btnBrowse.Text = "浏览…";
            btnBrowse.Font = fontButton;
            btnBrowse.Style = NeonButtonStyle.GhostViolet;
            btnBrowse.Location = new Point(580, 71);
            btnBrowse.Size = new Size(100, 30);
            card.Controls.Add(btnBrowse);

            btnDoubao = new NeonButton();
            btnDoubao.Text = "豆包写文案";
            btnDoubao.Font = fontButton;
            btnDoubao.Style = NeonButtonStyle.CyanAccent;
            btnDoubao.Location = new Point(688, 71);
            btnDoubao.Size = new Size(148, 30);
            card.Controls.Add(btnDoubao);

            // Row 3: 条数 / 前台 ms/条 / 后台 秒/条
            card.Controls.Add(CreateRowLabel("条数", 16, 124, 76));
            numCount = new DarkNumericBox();
            numCount.Location = new Point(98, 119);
            numCount.Size = new Size(132, 30);
            numCount.Font = fontBase;
            numCount.Minimum = 0;
            numCount.Maximum = 100000;
            numCount.Increment = 1;
            numCount.Value = 50;
            card.Controls.Add(numCount);
            card.Controls.Add(CreateUnitLabel("条", 236, 124, 24));

            card.Controls.Add(CreateRowLabel("前台 ms/条", 302, 124, 80));
            numEvery = new DarkNumericBox();
            numEvery.Location = new Point(386, 119);
            numEvery.Size = new Size(132, 30);
            numEvery.Font = fontBase;
            numEvery.Minimum = 500;
            numEvery.Maximum = 600000;
            numEvery.Increment = 200;
            numEvery.Value = 2800;
            card.Controls.Add(numEvery);
            card.Controls.Add(CreateUnitLabel("ms", 524, 124, 28));

            card.Controls.Add(CreateRowLabel("后台 秒/条", 594, 124, 80));
            numMean = new DarkNumericBox();
            numMean.Location = new Point(678, 119);
            numMean.Size = new Size(132, 30);
            numMean.Font = fontBase;
            numMean.Minimum = 1;
            numMean.Maximum = 600;
            numMean.Increment = 1;
            numMean.Value = 10;
            card.Controls.Add(numMean);
            card.Controls.Add(CreateUnitLabel("秒", 816, 124, 24));
        }

        // ============================================================
        // 6. 操作按钮栏（开始 / 停止 (F12) / 交接文档 + 快捷键提示）
        // ============================================================
        private void BuildActionBar()
        {
            btnStart = new NeonButton();
            btnStart.Text = "▶  开 始";
            btnStart.Font = fontButtonBold;
            btnStart.Style = NeonButtonStyle.PrimaryNeon;
            btnStart.Location = new Point(24, 390);
            btnStart.Size = new Size(152, 40);
            Controls.Add(btnStart);

            btnStop = new NeonButton();
            btnStop.Text = "■  停止 (F12)";
            btnStop.Font = fontButtonBold;
            btnStop.Style = NeonButtonStyle.DangerNeon;
            btnStop.Location = new Point(188, 390);
            btnStop.Size = new Size(146, 40);
            btnStop.Enabled = false;
            Controls.Add(btnStop);

            btnDoc = new NeonButton();
            btnDoc.Text = "交接文档";
            btnDoc.Font = fontButton;
            btnDoc.Style = NeonButtonStyle.GhostViolet;
            btnDoc.Location = new Point(346, 390);
            btnDoc.Size = new Size(112, 40);
            Controls.Add(btnDoc);

            ShortcutHintPanel hint = new ShortcutHintPanel();
            hint.Location = new Point(630, 398);
            hint.Size = new Size(246, 24);
            hint.Font = fontLabel;
            hint.KeycapFont = fontKeycap;
            Controls.Add(hint);
        }

        // ============================================================
        // 7. 卡片 03：运行日志（多行只读等宽终端）
        // ============================================================
        private void BuildLogCard()
        {
            RoundedCardPanel card = new RoundedCardPanel();
            card.Location = new Point(24, 440);
            card.Size = new Size(852, 182);
            card.AccentColor = AccentViolet;
            card.SectionTitle = "03  运行日志";
            card.SectionFont = fontSection;
            card.SectionRightHint = "实时输出 · Consolas 终端";
            card.SectionHintFont = fontLabel;
            Controls.Add(card);

            RoundedTerminalBox termWrap = new RoundedTerminalBox();
            termWrap.Location = new Point(14, 33);
            termWrap.Size = new Size(824, 136);
            card.Controls.Add(termWrap);

            tbLog = new TextBox();
            tbLog.Location = new Point(10, 8);
            tbLog.Size = new Size(804, 120);
            tbLog.Multiline = true;
            tbLog.ReadOnly = true;
            tbLog.WordWrap = true;
            tbLog.ScrollBars = ScrollBars.Vertical;
            tbLog.BackColor = BgLog;
            tbLog.ForeColor = TextLog;
            tbLog.BorderStyle = BorderStyle.None;
            tbLog.Font = fontMono;
            tbLog.HandleCreated += delegate { ApplyDarkScrollbar(tbLog.Handle); };
            termWrap.Controls.Add(tbLog);
        }

        private void WireEvents()
        {
            btnStart.Click += OnStart;
            btnStop.Click += OnStop;
            btnDoc.Click += OnOpenDoc;
            btnNew.Click += OnNewAccount;
            btnOpen.Click += OnOpenWindow;
            btnDoubao.Click += OnDoubaoWrite;
            btnBrowse.Click += OnBrowseFile;

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 1500;
            timer.Tick += OnTimerTick;
            timer.Start();

            FormClosing += OnFormClosingHandler;
        }

        // ============================================================
        // 窗体背景自绘：顶部霓虹灯带 + 柔和舞台光晕 + 星芒图标
        // ============================================================
        private void OnFormPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 1) 左上玫粉舞台光晕
            DrawRadialGlow(g, new Rectangle(-60, -45, 420, 175), Color.FromArgb(30, AccentPink));

            // 2) 右上冰青舞台光晕
            DrawRadialGlow(g, new Rectangle(580, -40, 380, 160), Color.FromArgb(22, AccentCyan));

            // 3) 右下微弱紫雾层次 + 主按钮「开始」霓虹底光
            DrawRadialGlow(g, new Rectangle(540, 480, 440, 220), Color.FromArgb(14, AccentViolet));
            if (btnStart != null && btnStart.Enabled)
            {
                DrawRadialGlow(g, new Rectangle(8, 378, 184, 64), Color.FromArgb(30, AccentPink));
            }

            // 4) 顶部区域极细赛博斜线纹理（克制透明，仅作舞台细节）
            using (Pen gridPen = new Pen(Color.FromArgb(12, 0x9D, 0x6B, 0xFF), 1f))
            {
                for (int x = 440; x < 700; x += 22)
                {
                    g.DrawLine(gridPen, x, 6, x - 28, 66);
                }
            }

            // 5) 顶部 4px 赛博霓虹灯带（粉 → 紫 → 青）
            Rectangle strip = new Rectangle(0, 0, ClientSize.Width, 4);
            using (LinearGradientBrush br = new LinearGradientBrush(strip, AccentPink, AccentCyan, LinearGradientMode.Horizontal))
            {
                ColorBlend cb = new ColorBlend(3);
                cb.Colors = new Color[] { AccentPink, AccentViolet, AccentCyan };
                cb.Positions = new float[] { 0.0f, 0.5f, 1.0f };
                br.InterpolationColors = cb;
                g.FillRectangle(br, strip);
            }

            // 6) 灯带下方 10px 柔光溢散
            Rectangle bloom = new Rectangle(0, 4, ClientSize.Width, 10);
            using (LinearGradientBrush glowBr = new LinearGradientBrush(bloom, Color.FromArgb(34, AccentViolet), Color.FromArgb(0, AccentViolet), LinearGradientMode.Vertical))
            {
                g.FillRectangle(glowBr, bloom);
            }

            // 7) 标题左侧「妄想天使」霓虹四芒星徽记
            DrawSparkle(g, 33f, 29f, 9f, AccentCyan, AccentPink);
            DrawSparkle(g, 24f, 43f, 3.8f, AccentPink, AccentViolet);
        }

        private static void DrawRadialGlow(Graphics g, Rectangle bounds, Color centerColor)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(bounds);
                using (PathGradientBrush pgb = new PathGradientBrush(path))
                {
                    pgb.CenterColor = centerColor;
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, centerColor) };
                    g.FillPath(pgb, path);
                }
            }
        }

        private static void DrawSparkle(Graphics g, float cx, float cy, float r, Color c1, Color c2)
        {
            float inner = r * 0.28f;
            PointF[] pts = new PointF[]
            {
                new PointF(cx, cy - r),
                new PointF(cx + inner, cy - inner),
                new PointF(cx + r, cy),
                new PointF(cx + inner, cy + inner),
                new PointF(cx, cy + r),
                new PointF(cx - inner, cy + inner),
                new PointF(cx - r, cy),
                new PointF(cx - inner, cy - inner)
            };
            RectangleF rect = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            using (LinearGradientBrush br = new LinearGradientBrush(rect, c1, c2, 45f))
            {
                g.FillPolygon(br, pts);
            }
        }

        // ============================================================
        // 轻量标签工厂
        // ============================================================
        private Label CreateFieldLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = fontLabel;
            l.ForeColor = TextSecondary;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 17);
            return l;
        }

        private Label CreateRowLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = fontBase;
            l.ForeColor = TextPrimary;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 20);
            return l;
        }

        private Label CreateUnitLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = fontLabel;
            l.ForeColor = TextSecondary;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 20);
            return l;
        }

        // ============================================================
        // Node.js 环境检测与便携安装
        // ============================================================
        private void CheckNodeAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool inPath;
                string found = FindNodeExe(out inPath);
                string version = null;
                if (!string.IsNullOrEmpty(found))
                {
                    version = QueryNodeVersion(found);
                }

                SafeUi(delegate
                {
                    detectedNodePath = found;
                    nodeInSystemPath = inPath;
                    if (!string.IsNullOrEmpty(found))
                    {
                        string verText = string.IsNullOrEmpty(version) ? "" : (" " + version);
                        string shortPath = ShortenPath(found, 48);
                        envStrip.SetStatus("Node.js 已就绪" + verText + "  ·  " + shortPath, AccentMint);
                        tip.SetToolTip(envStrip, "Node.js 路径：" + found);
                        btnInstallNode.Style = NeonButtonStyle.GhostViolet;
                    }
                    else
                    {
                        envStrip.SetStatus("Node.js 未安装  ·  后台 CDP 模式需要 Node，点右侧一键安装便携版", AccentCrimson);
                        tip.SetToolTip(envStrip, "点击「安装 Node」将通过 src\\node-env.ps1 -Install 下载便携版到 tools\\node");
                        btnInstallNode.Style = NeonButtonStyle.CyanAccent;
                    }
                });
            });
        }

        private string FindNodeExe(out bool inPath)
        {
            inPath = false;

            // 1) 优先查项目内便携版 tools\node
            string toolsNode = Path.Combine(ROOT, @"tools\node");
            try
            {
                if (Directory.Exists(toolsNode))
                {
                    string[] hits = Directory.GetFiles(toolsNode, "node.exe", SearchOption.AllDirectories);
                    if (hits.Length > 0) return hits[0];
                }
            }
            catch { }

            // 2) 查环境变量 PATH
            try
            {
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] dirs = pathEnv.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string dir = dirs[i].Trim().Trim('"');
                    if (string.IsNullOrEmpty(dir)) continue;
                    string cand = Path.Combine(dir, "node.exe");
                    if (File.Exists(cand))
                    {
                        inPath = true;
                        return cand;
                    }
                }
            }
            catch { }

            // 3) 常见安装位置
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] cands = new string[]
            {
                @"C:\Program Files\nodejs\node.exe",
                Path.Combine(localApp, @"Programs\nodejs\node.exe")
            };
            for (int i = 0; i < cands.Length; i++)
            {
                if (File.Exists(cands[i])) return cands[i];
            }

            return null;
        }

        private string QueryNodeVersion(string exePath)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exePath, "--version");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string outStr = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    return (outStr ?? "").Trim();
                }
            }
            catch
            {
                return "";
            }
        }

        private static string ShortenPath(string fullPath, int maxLen)
        {
            if (string.IsNullOrEmpty(fullPath) || fullPath.Length <= maxLen) return fullPath;
            int keepTail = Math.Max(16, maxLen - 18);
            return fullPath.Substring(0, 14) + "…" + fullPath.Substring(fullPath.Length - keepTail);
        }

        private void OnInstallNode(object sender, EventArgs e)
        {
            if (nodeInstallProc != null && !nodeInstallProc.HasExited)
            {
                Log("Node.js 安装正在进行中，请稍候…");
                return;
            }

            string script = Path.Combine(ROOT, @"src\node-env.ps1");
            if (!File.Exists(script))
            {
                Log("未找到安装脚本：" + script);
                return;
            }

            btnInstallNode.Enabled = false;
            btnInstallNode.Text = "安装中…";
            envStrip.SetStatus("正在检测 / 下载便携版 Node.js（约 30MB，日志见下方）…", AccentCyan);
            Log("[Node] 开始执行 src\\node-env.ps1 -Install …");

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(
                        "powershell.exe",
                        "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Install"
                    );
                    psi.WorkingDirectory = ROOT;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;

                    Process p = new Process();
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object s2, DataReceivedEventArgs ev)
                    {
                        if (!string.IsNullOrEmpty(ev.Data))
                            SafeUi(delegate { Log("[Node] " + ev.Data); });
                    };
                    p.ErrorDataReceived += delegate(object s2, DataReceivedEventArgs ev)
                    {
                        if (!string.IsNullOrEmpty(ev.Data))
                            SafeUi(delegate { Log("[Node ERR] " + ev.Data); });
                    };

                    nodeInstallProc = p;
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                    int exitCode = p.ExitCode;
                    nodeInstallProc = null;
                    p.Dispose();

                    SafeUi(delegate
                    {
                        Log(exitCode == 0 ? "[Node] 环境检查/安装完成。" : ("[Node] 退出码：" + exitCode));
                        btnInstallNode.Text = "安装 Node";
                        btnInstallNode.Enabled = true;
                    });
                    CheckNodeAsync();
                }
                catch (Exception ex)
                {
                    nodeInstallProc = null;
                    SafeUi(delegate
                    {
                        Log("[Node] 执行失败: " + ex.Message);
                        btnInstallNode.Text = "安装 Node";
                        btnInstallNode.Enabled = true;
                    });
                    CheckNodeAsync();
                }
            });
        }

        private void SafeUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                if (InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch { }
        }

        // ============================================================
        // 业务处理逻辑（保留原有全部功能）
        // ============================================================
        private void FillProfiles()
        {
            string prev = cbProfile.SelectedItem != null ? cbProfile.SelectedItem.ToString() : null;
            cbProfile.Items.Clear();
            if (Directory.Exists(ROOT))
            {
                string[] dirs = Directory.GetDirectories(ROOT, "profile*");
                for (int i = 0; i < dirs.Length; i++)
                {
                    cbProfile.Items.Add(Path.GetFileName(dirs[i]));
                }
            }

            if (!string.IsNullOrEmpty(prev))
            {
                int prevIdx = cbProfile.Items.IndexOf(prev);
                if (prevIdx >= 0) { cbProfile.SelectedIndex = prevIdx; return; }
            }

            int idx = cbProfile.Items.IndexOf("profile-b");
            if (idx >= 0) cbProfile.SelectedIndex = idx;
            else if (cbProfile.Items.Count > 0) cbProfile.SelectedIndex = 0;
        }

        private void Log(string s)
        {
            if (tbLog.TextLength > 0 && !tbLog.Text.EndsWith(Environment.NewLine))
            {
                tbLog.AppendText(Environment.NewLine);
            }
            tbLog.AppendText(s + Environment.NewLine);
            tbLog.SelectionStart = tbLog.TextLength;
            tbLog.ScrollToCaret();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            TailLog();
            if (proc != null && proc.HasExited)
            {
                proc = null;
                btnStart.Enabled = true;
                btnStop.Enabled = false;
                statusPill.SetState("就绪 · 任务已结束", AccentCyan);
            }
        }

        private void TailLog()
        {
            try
            {
                if (!string.IsNullOrEmpty(logPath) && File.Exists(logPath))
                {
                    string[] lines = File.ReadAllLines(logPath, Encoding.UTF8);
                    int from = Math.Max(0, lines.Length - 40);
                    string snapshot = string.Join(Environment.NewLine, lines, from, lines.Length - from);
                    if (snapshot != lastLogSnapshot)
                    {
                        lastLogSnapshot = snapshot;
                        tbLog.Text = snapshot;
                        tbLog.SelectionStart = tbLog.TextLength;
                        tbLog.ScrollToCaret();
                    }
                }
            }
            catch { }
        }

        private bool PortAlive(int port)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/json/version");
                req.Timeout = 400;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    return resp.StatusCode == HttpStatusCode.OK;
                }
            }
            catch { return false; }
        }

        private bool PortFree(int port)
        {
            try
            {
                TcpListener l = new TcpListener(IPAddress.Loopback, port);
                l.Start();
                l.Stop();
                return true;
            }
            catch { return false; }
        }

        private int AutoPort()
        {
            for (int p = 9333; p <= 9360; p++) if (PortAlive(p)) return p;
            for (int p = 9333; p <= 9360; p++) if (PortFree(p)) return p;
            return 9333;
        }

        private string ChromeExe()
        {
            string[] cands = new string[]
            {
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
            };
            for (int i = 0; i < cands.Length; i++)
            {
                if (File.Exists(cands[i])) return cands[i];
            }
            return "chrome.exe";
        }

        private void OnBrowseFile(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                string outDir = Path.Combine(ROOT, "out");
                if (Directory.Exists(outDir)) dlg.InitialDirectory = outDir;
                dlg.Filter = "文本文件 (*.jsonl;*.txt)|*.jsonl;*.txt|所有文件 (*.*)|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    tbFile.Text = dlg.FileName;
                }
            }
        }

        private void OnOpenDoc(object sender, EventArgs e)
        {
            try
            {
                Process.Start("notepad.exe", Path.Combine(ROOT, @"docs\HANDOVER.md"));
            }
            catch { }
        }

        private void OnNewAccount(object sender, EventArgs e)
        {
            string name = Prompt("输入新账号的名字（英文/数字，将创建 profile-<名字>）", "acc1");
            if (string.IsNullOrWhiteSpace(name)) return;
            name = name.Trim();
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++) name = name.Replace(invalid[i], '_');

            string dir = Path.Combine(ROOT, "profile-" + name);
            try
            {
                Directory.CreateDirectory(dir);
                string url = cbPlatform.SelectedIndex == 0 ? "https://www.douyin.com/" : "https://www.xiaohongshu.com/";
                Process.Start(ChromeExe(), "--user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check --new-window " + url);
                FillProfiles();
                int createdIdx = cbProfile.Items.IndexOf(Path.GetFileName(dir));
                if (createdIdx >= 0) cbProfile.SelectedIndex = createdIdx;
                Log("已创建 " + Path.GetFileName(dir) + " 并打开浏览器，请扫码登录。（一个 profile 只登一个号）");
            }
            catch (Exception ex)
            {
                Log("创建失败: " + ex.Message);
            }
        }

        private void OnOpenWindow(object sender, EventArgs e)
        {
            if (cbProfile.SelectedItem == null) { Log("请先选账号"); return; }
            string dir = Path.Combine(ROOT, cbProfile.SelectedItem.ToString());
            string url = tbUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                url = cbPlatform.SelectedIndex == 0 ? "https://www.douyin.com/" : "https://www.xiaohongshu.com/";
            }
            try
            {
                Process.Start(ChromeExe(), "--user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check --new-window " + url);
                Log("已打开普通 Chrome 窗口（无调试端口）:" + dir);
            }
            catch (Exception ex)
            {
                Log("打开失败: " + ex.Message);
            }
        }

        private void OnStart(object sender, EventArgs e)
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
            lastLogSnapshot = null;
            try { File.Delete(logPath); } catch { }

            string inner;
            if (front)
            {
                if (platform == "xhs")
                {
                    inner = "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + ROOT + "\\src\\os-send-xhs.ps1\" -ProfileDir " + profile + " -File \"" + file + "\" -EveryMs " + (int)numEvery.Value;
                    if (count > 0) inner += " -Limit " + count;
                    Log("启动：前台 OS 级（小红书）· " + profile + " （输入框与发送按钮由 UIA 自动定位）");
                }
                else
                {
                    inner = "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + ROOT + "\\src\\os-send-dy.ps1\" -ProfileDir " + profile + " -File \"" + file + "\" -EveryMs " + (int)numEvery.Value + " -VerifyEvery 0";
                    if (count > 0) inner += " -Limit " + count;
                    int port = AutoPort();
                    Log("启动：前台 OS 级 · " + profile + " （输入框由 UIA 自动定位，无需坐标；预留端口 " + port + "）");
                }
            }
            else
            {
                int port = AutoPort();
                string nodeExe = (!nodeInSystemPath && !string.IsNullOrEmpty(detectedNodePath) && File.Exists(detectedNodePath))
                    ? ("\"" + detectedNodePath + "\"")
                    : "node";
                inner = nodeExe + " src\\send.js --platform " + platform + " --url \"" + url + "\" --port " + port + " --profile \"" + ROOT + "\\" + profile + "\" --file \"" + file + "\" --type-mode keys --burst on --mean-sec " + (int)numMean.Value + " --send";
                if (count > 0) inner += " --limit " + count;
                Log("启动：后台 CDP · " + profile + " · 端口 " + port + "（自动）");
            }

            string cmd = "Set-Location '" + ROOT + "'; & " + inner + " *> '" + logPath + "'";
            ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + cmd.Replace("\"", "\\\"") + "\"");
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            proc = Process.Start(psi);

            btnStart.Enabled = false;
            btnStop.Enabled = true;
            statusPill.SetState("运行中 · F12 停止", AccentPink);
        }


        private static string JsonEscape(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u" + ((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private void OnDoubaoWrite(object sender, EventArgs e)
        {
            string url = tbUrl.Text.Trim();
            string prompt =
                "根据下面这条内容写 70 条真实用户评论，每行一条。\r\n" +
                "写法要求：口语化，不要书面语；长度混着来（短句/中句/长句）；大约三成句子结尾不带标点；" +
                "不要 emoji、不要编号、不要引号、不要重复句式。\r\n" +
                "内容：\r\n" + (string.IsNullOrEmpty(url) ? "（把视频链接或内容简介粘在这里）" : url);

            try { Clipboard.SetText(prompt); } catch { }
            try { Process.Start("https://www.doubao.com/chat/"); } catch { }

            var f = new Form();
            f.Text = "豆包写文案";
            f.Size = new Size(720, 540);
            f.StartPosition = FormStartPosition.CenterParent;
            f.BackColor = BgWindow; f.ForeColor = TextPrimary; f.Font = fontBase;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;

            var lbl = new Label();
            lbl.Text = "提示词已复制到剪贴板，豆包已在浏览器打开。\r\n粘进去 → 发送 → 把豆包的回答整段复制 → 粘到下面，点「生成文案」。";
            lbl.AutoSize = false; lbl.Size = new Size(660, 44); lbl.Location = new Point(16, 12);
            lbl.ForeColor = TextSecondary;

            var box = new TextBox();
            box.Multiline = true; box.ScrollBars = ScrollBars.Vertical;
            box.Location = new Point(16, 62); box.Size = new Size(670, 370);
            box.BackColor = BgCardTop; box.ForeColor = TextPrimary; box.BorderStyle = BorderStyle.FixedSingle;
            box.Font = fontMono;

            var ok = new Button();
            ok.Text = "生成文案"; ok.Location = new Point(500, 450); ok.Size = new Size(110, 34);
            ok.BackColor = AccentPink; ok.ForeColor = TextOnNeon; ok.FlatStyle = FlatStyle.Flat; ok.FlatAppearance.BorderSize = 0;
            var cancel = new Button();
            cancel.Text = "取消"; cancel.Location = new Point(620, 450); cancel.Size = new Size(66, 34);
            cancel.BackColor = BgCardTop; cancel.ForeColor = TextPrimary; cancel.FlatStyle = FlatStyle.Flat;

            f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
            ok.Click += delegate
            {
                string raw = box.Text ?? "";
                var lines = raw.Replace("\r", "").Split('\n');
                var keep = new List<string>();
                foreach (var l0 in lines)
                {
                    string l = (l0 ?? "").Trim();
                    if (l.Length == 0) continue;
                    l = System.Text.RegularExpressions.Regex.Replace(l, @"^\s*\d+[.、)\]]\s*", "").Trim();
                    if (l.Length == 0) continue;
                    keep.Add(l);
                }
                var seen = new HashSet<string>();
                var uniq = new List<string>();
                foreach (var k in keep) if (seen.Add(k)) uniq.Add(k);
                if (uniq.Count == 0) { Log("豆包返回里没有可用行"); return; }

                Directory.CreateDirectory(Path.Combine(ROOT, "out"));
                string path = Path.Combine(ROOT, "out", "doubao-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".jsonl");
                var sb = new StringBuilder();
                foreach (var u in uniq) sb.AppendLine("{\"text\":\"" + JsonEscape(u) + "\"}");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                tbFile.Text = path;
                Log("文案已生成：" + uniq.Count + " 条 → " + path);
                f.Close();
            };
            cancel.Click += delegate { f.Close(); };
            f.ShowDialog(this);
        }

        private void OnStop(object sender, EventArgs e)
        {
            try { File.WriteAllText(Path.Combine(ROOT, @"out\os-stop.txt"), "stop"); } catch { }
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
            proc = null;
            Log("已停止");
            btnStart.Enabled = true;
            btnStop.Enabled = false;
            statusPill.SetState("已停止 · 等待启动", AccentCyan);
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F12 && btnStop.Enabled)
            {
                e.Handled = true;
                OnStop(sender, EventArgs.Empty);
            }
        }

        private void OnFormClosingHandler(object sender, FormClosingEventArgs e)
        {
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
            try { if (nodeInstallProc != null && !nodeInstallProc.HasExited) nodeInstallProc.Kill(); } catch { }
        }

        // ============================================================
        // 主题化「新建账号」弹窗
        // ============================================================
        private string Prompt(string text, string def)
        {
            using (Form f = new Form())
            {
                f.Text = "新建账号";
                f.ClientSize = new Size(430, 152);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.BackColor = BgWindow;
                f.ForeColor = TextPrimary;
                f.Font = fontBase;
                f.HandleCreated += delegate { ApplyDarkTitleBar(f.Handle); };
                f.Paint += delegate(object s, PaintEventArgs pe)
                {
                    Rectangle r = new Rectangle(0, 0, f.ClientSize.Width, 3);
                    using (LinearGradientBrush br = new LinearGradientBrush(r, AccentPink, AccentCyan, 0f))
                    {
                        pe.Graphics.FillRectangle(br, r);
                    }
                };

                Label l = new Label();
                l.Text = text;
                l.Font = fontLabel;
                l.ForeColor = TextSecondary;
                l.AutoSize = true;
                l.Location = new Point(20, 20);
                f.Controls.Add(l);

                DarkTextBox t = new DarkTextBox();
                t.Text = def;
                t.Font = fontBase;
                t.Location = new Point(20, 48);
                t.Size = new Size(390, 32);
                f.Controls.Add(t);

                NeonButton ok = new NeonButton();
                ok.Text = "确 定";
                ok.Font = fontButtonBold;
                ok.Style = NeonButtonStyle.PrimaryNeon;
                ok.Location = new Point(226, 98);
                ok.Size = new Size(88, 34);
                ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
                f.Controls.Add(ok);

                NeonButton cancel = new NeonButton();
                cancel.Text = "取 消";
                cancel.Font = fontButton;
                cancel.Style = NeonButtonStyle.GhostViolet;
                cancel.Location = new Point(322, 98);
                cancel.Size = new Size(88, 34);
                cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
                f.Controls.Add(cancel);

                f.KeyPreview = true;
                f.KeyDown += delegate(object s, KeyEventArgs ke)
                {
                    if (ke.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; f.Close(); }
                    else if (ke.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; f.Close(); }
                };

                return f.ShowDialog(this) == DialogResult.OK ? t.Text : null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (timer != null) timer.Dispose();
                if (tip != null) tip.Dispose();
                if (fontTitle != null) fontTitle.Dispose();
                if (fontSubtitle != null) fontSubtitle.Dispose();
                if (fontSection != null) fontSection.Dispose();
                if (fontBase != null) fontBase.Dispose();
                if (fontLabel != null) fontLabel.Dispose();
                if (fontButton != null) fontButton.Dispose();
                if (fontButtonBold != null) fontButtonBold.Dispose();
                if (fontBadge != null) fontBadge.Dispose();
                if (fontKeycap != null) fontKeycap.Dispose();
                if (fontMono != null) fontMono.Dispose();
            }
            base.Dispose(disposing);
        }

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    // ============================================================
    // 自绘几何工具
    // ============================================================
    internal static class DrawUtil
    {
        public static GraphicsPath CreateRoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void DrawGlowDot(Graphics g, float cx, float cy, float r, Color color)
        {
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(55, color)))
            {
                g.FillEllipse(halo, cx - r * 1.9f, cy - r * 1.9f, r * 3.8f, r * 3.8f);
            }
            using (SolidBrush core = new SolidBrush(color))
            {
                g.FillEllipse(core, cx - r, cy - r, r * 2f, r * 2f);
            }
        }
    }

    // ============================================================
    // 自绘控件 1：圆角玻璃卡片面板（带顶部高光与霓虹指示条）
    // ============================================================
    internal class RoundedCardPanel : Panel
    {
        public Color AccentColor;
        public string SectionTitle;
        public Font SectionFont;
        public string SectionRightHint;
        public Font SectionHintFont;
        public bool HasDivider;
        public int DividerY;

        public RoundedCardPanel()
        {
            AccentColor = MainForm.AccentCyan;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 10f))
            {
                // 垂直渐变紫幕底色
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    ClientRectangle, MainForm.BgCardTop, MainForm.BgCardBottom, LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, path);
                }

                // 左上角柔和霓虹点缀光晕（裁剪在卡片圆角内）
                Region prevClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(-30, -30, 210, 90);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(20, AccentColor);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, AccentColor) };
                        g.FillPath(pgb, gp);
                    }
                }
                g.Clip = prevClip;

                // 1px 外描边
                using (Pen border = new Pen(MainForm.BorderSubtle, 1f))
                {
                    g.DrawPath(border, path);
                }

                // 顶部内高光细线（玻璃浮层质感）
                using (Pen hi = new Pen(Color.FromArgb(28, 220, 205, 255), 1f))
                {
                    g.DrawLine(hi, 12, 1.5f, Width - 12, 1.5f);
                }
            }

            // 分区标题（霓虹小竖条 + 文字）
            if (!string.IsNullOrEmpty(SectionTitle))
            {
                using (GraphicsPath bar = DrawUtil.CreateRoundRect(new RectangleF(14f, 11f, 3.2f, 13f), 1.6f))
                using (SolidBrush barBr = new SolidBrush(AccentColor))
                {
                    g.FillPath(barBr, bar);
                }

                Font sf = SectionFont ?? Font;
                TextRenderer.DrawText(
                    g, SectionTitle, sf, new Rectangle(23, 8, 240, 20), AccentColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }

            // 右上角弱提示
            if (!string.IsNullOrEmpty(SectionRightHint))
            {
                Font hf = SectionHintFont ?? Font;
                TextRenderer.DrawText(
                    g, SectionRightHint, hf, new Rectangle(Width - 240, 8, 224, 20), MainForm.TextMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            // 可选内部分隔线（中间实、两端渐隐）
            if (HasDivider && DividerY > 0 && DividerY < Height)
            {
                Rectangle divRect = new Rectangle(16, DividerY, Width - 32, 1);
                using (LinearGradientBrush dbr = new LinearGradientBrush(divRect, Color.Transparent, Color.Transparent, 0f))
                {
                    ColorBlend cb = new ColorBlend(4);
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(20, MainForm.DividerLine),
                        MainForm.DividerLine,
                        MainForm.DividerLine,
                        Color.FromArgb(20, MainForm.DividerLine)
                    };
                    cb.Positions = new float[] { 0f, 0.12f, 0.88f, 1f };
                    dbr.InterpolationColors = cb;
                    g.FillRectangle(dbr, divRect);
                }
            }
        }
    }

    // ============================================================
    // 自绘控件 2：运行环境状态行（Node.js 检测状态条）
    // ============================================================
    internal class EnvStatusStrip : Panel
    {
        private string statusText;
        private Color indicatorColor;

        public EnvStatusStrip()
        {
            statusText = "";
            indicatorColor = MainForm.AccentCyan;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void SetStatus(string text, Color color)
        {
            statusText = text ?? "";
            indicatorColor = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 9f))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    ClientRectangle, MainForm.BgEnvTop, MainForm.BgEnvBottom, LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, path);
                }

                // 左侧微光溢出
                Region prevClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (LinearGradientBrush sideGlow = new LinearGradientBrush(
                    new Rectangle(0, 0, 140, Height),
                    Color.FromArgb(26, indicatorColor),
                    Color.FromArgb(0, indicatorColor),
                    LinearGradientMode.Horizontal))
                {
                    g.FillRectangle(sideGlow, 0, 0, 140, Height);
                }
                g.Clip = prevClip;

                using (Pen border = new Pen(MainForm.BorderSubtle, 1f))
                {
                    g.DrawPath(border, path);
                }
            }

            // 左侧状态竖条
            using (GraphicsPath bar = DrawUtil.CreateRoundRect(new RectangleF(10f, 10f, 3f, Height - 20f), 1.5f))
            using (SolidBrush br = new SolidBrush(indicatorColor))
            {
                g.FillPath(br, bar);
            }

            // ENV 标签小胶囊
            RectangleF tagRect = new RectangleF(22f, 10f, 62f, 20f);
            using (GraphicsPath tagPath = DrawUtil.CreateRoundRect(tagRect, 5f))
            using (SolidBrush tagBg = new SolidBrush(Color.FromArgb(0x1C, 0x16, 0x36)))
            using (Pen tagPen = new Pen(Color.FromArgb(65, indicatorColor), 1f))
            {
                g.FillPath(tagBg, tagPath);
                g.DrawPath(tagPen, tagPath);
            }
            using (Font tagFont = new Font("Microsoft YaHei UI", 7.75f, FontStyle.Bold))
            {
                TextRenderer.DrawText(
                    g, "运行环境", tagFont, Rectangle.Round(tagRect), MainForm.TextSecondary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            }

            // 发光状态灯
            DrawUtil.DrawGlowDot(g, 98f, Height / 2f, 3.6f, indicatorColor);

            // Node.js 状态文字
            Rectangle textRect = new Rectangle(110, 0, Width - 230, Height);
            TextRenderer.DrawText(
                g, statusText, Font, textRect, MainForm.TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // ============================================================
    // 自绘控件 3：顶部一周年徽章 & 右上角运行状态胶囊
    // ============================================================
    internal class AnniversaryBadge : Control
    {
        public AnniversaryBadge()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, Height / 2f))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    ClientRectangle,
                    Color.FromArgb(0x13, 0x2A, 0x3E),
                    Color.FromArgb(0x1B, 0x17, 0x3A),
                    LinearGradientMode.Horizontal))
                {
                    g.FillPath(bg, path);
                }
                using (Pen border = new Pen(MainForm.BadgeBorder, 1f))
                {
                    g.DrawPath(border, path);
                }
            }

            TextRenderer.DrawText(
                g, Text, Font, ClientRectangle, MainForm.AccentCyan,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal class StatusPill : Control
    {
        private string labelText;
        private Color dotColor;

        public StatusPill()
        {
            labelText = "就绪 · 等待启动";
            dotColor = MainForm.AccentCyan;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void SetState(string text, Color color)
        {
            labelText = text ?? "";
            dotColor = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, Height / 2f))
            {
                using (SolidBrush bg = new SolidBrush(MainForm.StatusBg))
                {
                    g.FillPath(bg, path);
                }
                using (Pen border = new Pen(Color.FromArgb(110, dotColor), 1f))
                {
                    g.DrawPath(border, path);
                }
            }

            DrawUtil.DrawGlowDot(g, 16f, Height / 2f, 3.6f, dotColor);

            Rectangle textRect = new Rectangle(27, 0, Width - 35, Height);
            TextRenderer.DrawText(
                g, labelText, Font, textRect, dotColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }
    }

    // ============================================================
    // 自绘控件 4：霓虹圆角按钮（支持悬停、按下、禁用高可读）
    // ============================================================
    internal enum NeonButtonStyle
    {
        PrimaryNeon,
        DangerNeon,
        CyanAccent,
        GhostViolet
    }

    internal class NeonButton : Control
    {
        private NeonButtonStyle style;
        private bool hovered;
        private bool pressed;
        private bool focused;

        public NeonButtonStyle Style
        {
            get { return style; }
            set { style = value; Invalidate(); }
        }

        public NeonButton()
        {
            style = NeonButtonStyle.GhostViolet;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) { pressed = true; Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (pressed) { pressed = false; Invalidate(); }
            base.OnMouseUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { focused = true; Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { focused = false; Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            hovered = false;
            pressed = false;
            Invalidate();
            base.OnEnabledChanged(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float radius = 7f;

            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, radius))
            {
                Color c1, c2, borderColor, textColor;

                if (!Enabled)
                {
                    if (style == NeonButtonStyle.PrimaryNeon)
                    {
                        c1 = Color.FromArgb(0x46, 0x20, 0x45);
                        c2 = Color.FromArgb(0x37, 0x1B, 0x47);
                        borderColor = Color.FromArgb(0x66, 0x33, 0x69);
                        textColor = Color.FromArgb(0xA6, 0x89, 0xB5);
                    }
                    else
                    {
                        c1 = Color.FromArgb(0x1A, 0x13, 0x2B);
                        c2 = Color.FromArgb(0x16, 0x10, 0x24);
                        borderColor = Color.FromArgb(0x36, 0x2A, 0x52);
                        textColor = Color.FromArgb(0x78, 0x6A, 0x9C);
                    }
                }
                else if (style == NeonButtonStyle.PrimaryNeon)
                {
                    if (pressed)
                    {
                        c1 = Color.FromArgb(0xD8, 0x34, 0x97);
                        c2 = Color.FromArgb(0xB4, 0x2D, 0xCB);
                    }
                    else if (hovered)
                    {
                        c1 = Color.FromArgb(0xFF, 0x6B, 0xC6);
                        c2 = Color.FromArgb(0xE8, 0x5B, 0xFA);
                    }
                    else
                    {
                        c1 = MainForm.AccentPink;
                        c2 = MainForm.AccentMagenta;
                    }
                    borderColor = Color.FromArgb(90, 255, 220, 245);
                    textColor = MainForm.TextOnNeon;
                }
                else if (style == NeonButtonStyle.DangerNeon)
                {
                    if (pressed)
                    {
                        c1 = Color.FromArgb(0x4F, 0x1B, 0x40);
                        c2 = Color.FromArgb(0x3B, 0x14, 0x31);
                    }
                    else if (hovered)
                    {
                        c1 = Color.FromArgb(0x44, 0x19, 0x39);
                        c2 = Color.FromArgb(0x31, 0x13, 0x2C);
                    }
                    else
                    {
                        c1 = Color.FromArgb(0x32, 0x14, 0x2C);
                        c2 = Color.FromArgb(0x24, 0x10, 0x24);
                    }
                    borderColor = hovered ? Color.FromArgb(0xFF, 0x70, 0x8A) : MainForm.AccentCrimson;
                    textColor = Color.FromArgb(0xFF, 0x86, 0x9E);
                }
                else if (style == NeonButtonStyle.CyanAccent)
                {
                    if (pressed)
                    {
                        c1 = Color.FromArgb(0x0E, 0x21, 0x32);
                        c2 = Color.FromArgb(0x0B, 0x1B, 0x2B);
                    }
                    else if (hovered)
                    {
                        c1 = Color.FromArgb(0x1A, 0x3E, 0x59);
                        c2 = Color.FromArgb(0x13, 0x2E, 0x45);
                    }
                    else
                    {
                        c1 = Color.FromArgb(0x13, 0x2D, 0x42);
                        c2 = Color.FromArgb(0x0F, 0x22, 0x36);
                    }
                    borderColor = hovered ? Color.FromArgb(0x70, 0xF2, 0xFF) : MainForm.AccentCyan;
                    textColor = Color.FromArgb(0x6E, 0xF1, 0xFF);
                }
                else // GhostViolet
                {
                    if (pressed)
                    {
                        c1 = Color.FromArgb(0x1A, 0x13, 0x32);
                        c2 = Color.FromArgb(0x15, 0x0F, 0x29);
                    }
                    else if (hovered)
                    {
                        c1 = Color.FromArgb(0x32, 0x25, 0x5B);
                        c2 = Color.FromArgb(0x26, 0x1C, 0x49);
                    }
                    else
                    {
                        c1 = Color.FromArgb(0x25, 0x1B, 0x45);
                        c2 = Color.FromArgb(0x1D, 0x15, 0x37);
                    }
                    borderColor = hovered ? MainForm.AccentViolet : Color.FromArgb(0x4F, 0x3D, 0x84);
                    textColor = Color.FromArgb(0xEE, 0xE6, 0xFF);
                }

                LinearGradientMode gradDir = (style == NeonButtonStyle.PrimaryNeon)
                    ? LinearGradientMode.Horizontal
                    : LinearGradientMode.Vertical;

                using (LinearGradientBrush br = new LinearGradientBrush(ClientRectangle, c1, c2, gradDir))
                {
                    g.FillPath(br, path);
                }

                // 顶部微高光
                if (Enabled)
                {
                    int hiAlpha = style == NeonButtonStyle.PrimaryNeon ? 75 : 22;
                    using (Pen hi = new Pen(Color.FromArgb(hiAlpha, 255, 255, 255), 1f))
                    {
                        g.DrawLine(hi, 8, 1.5f, Width - 8, 1.5f);
                    }
                }

                using (Pen pen = new Pen(focused && Enabled ? MainForm.AccentCyan : borderColor, 1f))
                {
                    g.DrawPath(pen, path);
                }

                Rectangle textRect = new Rectangle(2, pressed ? 1 : 0, Width - 4, Height);
                TextRenderer.DrawText(
                    g, Text, Font, textRect, textColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ============================================================
    // 自绘控件 5：深色圆角下拉框（彻底消除白色默认箭头与白边）
    // ============================================================
    internal class DarkComboBox : ComboBox
    {
        private const int WM_PAINT = 0x000F;
        private bool hovered;

        public Color OuterBackColor;

        public DarkComboBox()
        {
            OuterBackColor = MainForm.BgCardBottom;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 24;
            BackColor = MainForm.BgInput;
            ForeColor = MainForm.TextPrimary;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnDropDown(EventArgs e) { Invalidate(); base.OnDropDown(e); }
        protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }
        protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            bool isEdit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
            bool selected = !isEdit && ((e.State & DrawItemState.Selected) == DrawItemState.Selected);

            Color bg = selected ? MainForm.ComboSelectBg : MainForm.BgInput;
            Color fg = selected ? MainForm.AccentCyan : MainForm.TextPrimary;

            using (SolidBrush br = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(br, e.Bounds);
            }

            if (selected)
            {
                using (SolidBrush bar = new SolidBrush(MainForm.AccentCyan))
                {
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 2, 3, e.Bounds.Height - 4);
                }
            }

            string text = GetItemText(Items[e.Index]);
            Rectangle tr = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics, text, Font, tr, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_PAINT)
            {
                PaintCustomCombo();
            }
        }

        private void PaintCustomCombo()
        {
            using (Graphics g = Graphics.FromHwnd(Handle))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;

                // 用与父卡片完全对齐的垂直渐变盖住默认外框角落，实现无接缝圆角
                if (Parent != null && Parent.Height > 0)
                {
                    Rectangle gradRect = new Rectangle(0, -Top, Width, Parent.Height);
                    using (LinearGradientBrush outer = new LinearGradientBrush(
                        gradRect, MainForm.BgCardTop, MainForm.BgCardBottom, LinearGradientMode.Vertical))
                    {
                        g.FillRectangle(outer, ClientRectangle);
                    }
                }
                else
                {
                    using (SolidBrush outer = new SolidBrush(OuterBackColor))
                    {
                        g.FillRectangle(outer, ClientRectangle);
                    }
                }

                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                bool active = Focused || DroppedDown;

                using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 6f))
                {
                    using (SolidBrush fill = new SolidBrush(hovered && !active ? MainForm.BgInputHover : MainForm.BgInput))
                    {
                        g.FillPath(fill, path);
                    }

                    Color borderC = active ? MainForm.AccentCyan : (hovered ? MainForm.BorderHover : MainForm.BorderInput);
                    using (Pen pen = new Pen(borderC, 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }

                // 选中项文字
                string text = SelectedIndex >= 0 ? GetItemText(Items[SelectedIndex]) : "";
                Rectangle textRect = new Rectangle(9, 1, Width - 34, Height - 2);
                TextRenderer.DrawText(
                    g, text, Font, textRect, MainForm.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // 右侧分割竖线
                int divX = Width - 25;
                using (Pen divPen = new Pen(Color.FromArgb(0x28, 0x1F, 0x47), 1f))
                {
                    g.DrawLine(divPen, divX, 6, divX, Height - 7);
                }

                // 自绘 V 形箭头
                float cx = Width - 12.5f;
                float cy = Height / 2f;
                Color arrowC = (active || hovered) ? MainForm.AccentCyan : MainForm.TextSecondary;
                using (Pen arrowPen = new Pen(arrowC, 1.6f))
                {
                    arrowPen.StartCap = LineCap.Round;
                    arrowPen.EndCap = LineCap.Round;
                    arrowPen.LineJoin = LineJoin.Round;
                    PointF[] chevron = DroppedDown
                        ? new PointF[] { new PointF(cx - 3.6f, cy + 1.8f), new PointF(cx, cy - 2.0f), new PointF(cx + 3.6f, cy + 1.8f) }
                        : new PointF[] { new PointF(cx - 3.6f, cy - 1.8f), new PointF(cx, cy + 2.0f), new PointF(cx + 3.6f, cy - 1.8f) };
                    g.DrawLines(arrowPen, chevron);
                }
            }
        }
    }

    // ============================================================
    // 自绘控件 6：深色圆角文本框（冰青聚焦高亮 + 占位提示）
    // ============================================================
    internal class DarkTextBox : Control
    {
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private readonly TextBox tb;
        private bool hovered;
        private bool focused;
        private string placeholder;

        public override string Text
        {
            get { return tb.Text; }
            set { tb.Text = value ?? ""; }
        }

        public string Placeholder
        {
            get { return placeholder; }
            set
            {
                placeholder = value ?? "";
                ApplyPlaceholder();
            }
        }

        public DarkTextBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.IBeam;

            tb = new TextBox();
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = MainForm.BgInput;
            tb.ForeColor = MainForm.TextPrimary;
            tb.Enter += delegate { focused = true; Invalidate(); };
            tb.Leave += delegate { focused = false; Invalidate(); };
            tb.MouseEnter += delegate { hovered = true; Invalidate(); };
            tb.MouseLeave += delegate { hovered = false; Invalidate(); };
            tb.HandleCreated += delegate { ApplyPlaceholder(); };
            Controls.Add(tb);
        }

        private void ApplyPlaceholder()
        {
            if (tb.IsHandleCreated && !string.IsNullOrEmpty(placeholder))
            {
                try { SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, placeholder); } catch { }
            }
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            tb.Font = Font;
            LayoutInner();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInner();
        }

        private void LayoutInner()
        {
            int th = tb.PreferredHeight;
            int y = Math.Max(4, (Height - th) / 2);
            tb.Location = new Point(10, y);
            tb.Size = new Size(Math.Max(20, Width - 20), th);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { tb.Focus(); base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 6f))
            {
                using (SolidBrush fill = new SolidBrush(MainForm.BgInput))
                {
                    g.FillPath(fill, path);
                }

                Color borderC = focused ? MainForm.AccentCyan : (hovered ? MainForm.BorderHover : MainForm.BorderInput);
                using (Pen pen = new Pen(borderC, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }

    // ============================================================
    // 自绘控件 7：深色圆角数字步进框（彻底替换丑陋的白色 NumericUpDown）
    // ============================================================
    internal class DarkNumericBox : Control
    {
        private readonly TextBox tb;
        private readonly System.Windows.Forms.Timer repeatTimer;
        private decimal minimum;
        private decimal maximum;
        private decimal increment;
        private decimal currentValue;
        private bool focused;
        private bool hovered;
        private int hoverPart; // 0 = none, 1 = up, 2 = down
        private int pressedPart;
        private bool repeatInitial;

        public decimal Minimum
        {
            get { return minimum; }
            set { minimum = value; SetClamped(currentValue); }
        }

        public decimal Maximum
        {
            get { return maximum; }
            set { maximum = value; SetClamped(currentValue); }
        }

        public decimal Increment
        {
            get { return increment; }
            set { increment = value > 0 ? value : 1; }
        }

        public decimal Value
        {
            get
            {
                SyncFromText();
                return currentValue;
            }
            set { SetClamped(value); }
        }

        public DarkNumericBox()
        {
            minimum = 0;
            maximum = 100;
            increment = 1;
            currentValue = 0;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;

            tb = new TextBox();
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = MainForm.BgInput;
            tb.ForeColor = MainForm.TextPrimary;
            tb.Text = "0";
            tb.Enter += delegate { focused = true; Invalidate(); };
            tb.Leave += delegate { focused = false; SyncFromText(); Invalidate(); };
            tb.MouseEnter += delegate { hovered = true; Invalidate(); };
            tb.MouseLeave += delegate { hovered = false; Invalidate(); };
            tb.KeyPress += OnTextKeyPress;
            tb.KeyDown += OnTextKeyDown;
            Controls.Add(tb);

            repeatTimer = new System.Windows.Forms.Timer();
            repeatTimer.Tick += OnRepeatTick;
        }

        private void SetClamped(decimal v)
        {
            if (v < minimum) v = minimum;
            if (v > maximum) v = maximum;
            currentValue = v;
            string s = Convert.ToInt64(v).ToString();
            if (tb.Text != s) tb.Text = s;
        }

        private void SyncFromText()
        {
            decimal parsed;
            if (decimal.TryParse((tb.Text ?? "").Trim(), out parsed))
            {
                SetClamped(parsed);
            }
            else
            {
                SetClamped(currentValue);
            }
        }

        private void Step(int dir)
        {
            SyncFromText();
            SetClamped(currentValue + dir * increment);
        }

        private void OnTextKeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }
        }

        private void OnTextKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) { Step(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { Step(-1); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { SyncFromText(); e.Handled = true; e.SuppressKeyPress = true; }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.Delta > 0) Step(1);
            else if (e.Delta < 0) Step(-1);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            tb.Font = Font;
            LayoutInner();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInner();
        }

        private void LayoutInner()
        {
            int th = tb.PreferredHeight;
            int y = Math.Max(4, (Height - th) / 2);
            tb.Location = new Point(10, y);
            tb.Size = new Size(Math.Max(20, Width - 38), th);
        }

        private Rectangle UpRect() { return new Rectangle(Width - 25, 1, 24, Height / 2 - 1); }
        private Rectangle DownRect() { return new Rectangle(Width - 25, Height / 2, 24, Height - Height / 2 - 1); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int next = 0;
            if (UpRect().Contains(e.Location)) next = 1;
            else if (DownRect().Contains(e.Location)) next = 2;

            Cursor = next != 0 ? Cursors.Hand : Cursors.IBeam;
            if (next != hoverPart)
            {
                hoverPart = next;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            hoverPart = 0;
            pressedPart = 0;
            repeatTimer.Stop();
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (UpRect().Contains(e.Location))
                {
                    pressedPart = 1;
                    Step(1);
                    repeatInitial = true;
                    repeatTimer.Interval = 360;
                    repeatTimer.Start();
                    Invalidate();
                }
                else if (DownRect().Contains(e.Location))
                {
                    pressedPart = 2;
                    Step(-1);
                    repeatInitial = true;
                    repeatTimer.Interval = 360;
                    repeatTimer.Start();
                    Invalidate();
                }
                else
                {
                    tb.Focus();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressedPart = 0;
            repeatTimer.Stop();
            Invalidate();
            base.OnMouseUp(e);
        }

        private void OnRepeatTick(object sender, EventArgs e)
        {
            if (repeatInitial)
            {
                repeatInitial = false;
                repeatTimer.Interval = 65;
            }
            if (pressedPart == 1) Step(1);
            else if (pressedPart == 2) Step(-1);
            else repeatTimer.Stop();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 6f))
            {
                using (SolidBrush fill = new SolidBrush(MainForm.BgInput))
                {
                    g.FillPath(fill, path);
                }

                // 在圆角裁剪内绘制右侧步进按钮底色
                Region prevClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);

                Rectangle upR = UpRect();
                Rectangle dnR = DownRect();

                Color upBg = pressedPart == 1 ? Color.FromArgb(0x2E, 0x20, 0x57)
                           : (hoverPart == 1 ? Color.FromArgb(0x24, 0x1A, 0x45) : Color.FromArgb(0x16, 0x11, 0x2B));
                Color dnBg = pressedPart == 2 ? Color.FromArgb(0x2E, 0x20, 0x57)
                           : (hoverPart == 2 ? Color.FromArgb(0x24, 0x1A, 0x45) : Color.FromArgb(0x16, 0x11, 0x2B));

                using (SolidBrush brUp = new SolidBrush(upBg)) g.FillRectangle(brUp, upR);
                using (SolidBrush brDn = new SolidBrush(dnBg)) g.FillRectangle(brDn, dnR);

                using (Pen sep = new Pen(Color.FromArgb(0x2A, 0x20, 0x4C), 1f))
                {
                    g.DrawLine(sep, Width - 25, 1, Width - 25, Height - 2);
                    g.DrawLine(sep, Width - 25, Height / 2, Width - 1, Height / 2);
                }

                // 上下小箭头
                DrawArrow(g, upR, true, (hoverPart == 1 || pressedPart == 1) ? MainForm.AccentCyan : MainForm.TextSecondary);
                DrawArrow(g, dnR, false, (hoverPart == 2 || pressedPart == 2) ? MainForm.AccentCyan : MainForm.TextSecondary);

                g.Clip = prevClip;

                Color borderC = focused ? MainForm.AccentCyan : (hovered ? MainForm.BorderHover : MainForm.BorderInput);
                using (Pen pen = new Pen(borderC, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }

        private static void DrawArrow(Graphics g, Rectangle r, bool up, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f + (up ? 0.5f : -0.5f);
            PointF[] pts = up
                ? new PointF[] { new PointF(cx - 3.2f, cy + 1.8f), new PointF(cx, cy - 1.8f), new PointF(cx + 3.2f, cy + 1.8f) }
                : new PointF[] { new PointF(cx - 3.2f, cy - 1.8f), new PointF(cx, cy + 1.8f), new PointF(cx + 3.2f, cy - 1.8f) };
            using (SolidBrush br = new SolidBrush(color))
            {
                g.FillPolygon(br, pts);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && repeatTimer != null) repeatTimer.Dispose();
            base.Dispose(disposing);
        }
    }

    // ============================================================
    // 自绘控件 8：日志终端深色圆角容器 & 快捷键键帽提示
    // ============================================================
    internal class RoundedTerminalBox : Panel
    {
        public RoundedTerminalBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 7f))
            {
                using (SolidBrush bg = new SolidBrush(MainForm.BgLog))
                {
                    g.FillPath(bg, path);
                }
                using (Pen pen = new Pen(MainForm.DividerLine, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }

    internal class ShortcutHintPanel : Control
    {
        public Font KeycapFont;

        public ShortcutHintPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            TextRenderer.DrawText(
                g, "运行中按", Font, new Rectangle(0, 0, 122, Height), MainForm.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);

            RectangleF keyRect = new RectangleF(128f, 2f, 34f, Height - 4f);
            using (GraphicsPath kp = DrawUtil.CreateRoundRect(keyRect, 4f))
            using (SolidBrush kb = new SolidBrush(Color.FromArgb(0x21, 0x17, 0x3D)))
            using (Pen kpen = new Pen(Color.FromArgb(0x6D, 0x4E, 0xB8), 1f))
            {
                g.FillPath(kb, kp);
                g.DrawPath(kpen, kp);
            }
            TextRenderer.DrawText(
                g, "F12", KeycapFont ?? Font, Rectangle.Round(keyRect), MainForm.AccentCyan,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                g, "可立即停止", Font, new Rectangle(168, 0, Width - 168, Height), MainForm.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }
}
