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
        private readonly string ROOT = ResolveRoot();

        static string ResolveRoot()
        {
            // PowerShell 宿主时 Application.ExecutablePath 是 powershell.exe，不能用；
            // 启动器会用 COMMENT_BOT_ROOT 告诉我们真正的目录。
            string env = Environment.GetEnvironmentVariable("COMMENT_BOT_ROOT");
            if (!string.IsNullOrEmpty(env) && Directory.Exists(env)) return env;
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            if (File.Exists(Path.Combine(exeDir, @"src\ui\MainForm2.cs"))) return exeDir;
            string cwd = Environment.CurrentDirectory;
            if (File.Exists(Path.Combine(cwd, @"src\ui\MainForm2.cs"))) return cwd;
            return exeDir;
        }

        private readonly Font fontTitle;
        private readonly Font fontSubtitle;
        private readonly Font fontTech;
        private readonly Font fontSection;
        private readonly Font fontSectionNum;
        private readonly Font fontBase;
        private readonly Font fontNumeric;
        private readonly Font fontLabel;
        private readonly Font fontButton;
        private readonly Font fontButtonBold;
        private readonly Font fontBadge;
        private readonly Font fontKeycap;
        private readonly Font fontMono;
        private readonly Font fontEnvTag;

        private StageTitleControl stageTitle;
        private AnniversaryBadge annivBadge;
        private StageSubtitleControl stageSub;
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
        private Process observerProc;
        private string observerLogPath;
        private static readonly object observerLock = new object();
        private Process nodeInstallProc;
        private string logPath;
        private string lastLogSnapshot;
        private string detectedNodePath;
        private bool nodeInSystemPath;
        private System.Windows.Forms.Timer timer;

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        static float GetSystemScale()
        {
            try
            {
                IntPtr dc = GetDC(IntPtr.Zero);
                int dpi = GetDeviceCaps(dc, 88);   // LOGPIXELSX
                ReleaseDC(IntPtr.Zero, dc);
                if (dpi > 48 && dpi < 600) return dpi / 96f;
            }
            catch { }
            return 1f;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GetConsoleWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public static float DpiScale = 1f;

        internal static int S(int v) { return (int)Math.Round(v * DpiScale); }
        internal static float Sf(float v) { return v * DpiScale; }
        internal static float PenW(float v) { return Math.Max(1f, v * DpiScale); }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        void DetectDpiScale()
        {
            try
            {
                float s = GetSystemScale();
                if (s > 0.5f && s < 6f) DpiScale = s;
            }
            catch { }
        }

        void ApplyDpiScale()
        {
            try
            {
                float s = GetSystemScale();
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(ROOT, "out", "dpi.txt"), "scale=" + s); } catch { }
                if (s > 0.5f && s < 6f) DpiScale = s;
                if (s > 1.02f)
                {
                    SuspendLayout();
                    Scale(new SizeF(s, s));
                    ClientSize = new Size((int)Math.Round(900 * s), (int)Math.Round(640 * s));
                    ResumeLayout(true);
                    try { System.IO.File.WriteAllText(System.IO.Path.Combine(ROOT, "out", "dpi.txt"), "s=" + s + " client=" + ClientSize.Width + "x" + ClientSize.Height); } catch { }
                }
                SyncComboHeights();
                LayoutHeaderAfterScale();
            }
            catch (Exception ex)
            {
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(ROOT, "out", "dpi.txt"), "EX: " + ex.Message); } catch { }
            }
        }

        private void SyncComboHeights()
        {
            if (btnNew == null) return;
            int targetH = btnNew.Height;
            if (cbPlatform != null) cbPlatform.SyncHeight(targetH);
            if (cbMode != null) cbMode.SyncHeight(targetH);
            if (cbProfile != null) cbProfile.SyncHeight(targetH);
        }

        private void LayoutHeaderAfterScale()
        {
            if (stageTitle == null || annivBadge == null) return;
            try
            {
                using (Graphics g = CreateGraphics())
                {
                    int badgeIdealW = annivBadge.MeasureIdealWidth(g);
                    annivBadge.Width = Math.Max(S(148), badgeIdealW);

                    int idealW = stageTitle.MeasureIdealWidth(g);
                    int maxTitleW = (statusPill != null ? statusPill.Left - annivBadge.Width - S(28) : ClientSize.Width - S(240)) - stageTitle.Left;
                    if (maxTitleW > S(140) && idealW > maxTitleW) idealW = maxTitleW;
                    stageTitle.Width = Math.Max(S(180), idealW);
                }
                int bx = stageTitle.Right + S(12);
                if (statusPill != null && bx + annivBadge.Width > statusPill.Left - S(14))
                {
                    bx = Math.Max(stageTitle.Right + S(6), statusPill.Left - annivBadge.Width - S(14));
                }
                int by = stageTitle.Top + (stageTitle.Height - annivBadge.Height) / 2;
                annivBadge.Location = new Point(bx, by);
            }
            catch { }
        }

        private static void ScaleDialogForm(Form f, int logicalW, int logicalH)
        {
            float s = DpiScale;
            if (s > 1.02f)
            {
                f.SuspendLayout();
                f.Scale(new SizeF(s, s));
                f.ClientSize = new Size((int)Math.Round(logicalW * s), (int)Math.Round(logicalH * s));
                f.ResumeLayout(true);
            }
            else
            {
                f.ClientSize = new Size(logicalW, logicalH);
            }
        }

        public MainForm()
        {
            DetectDpiScale();

            fontTitle      = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold | FontStyle.Italic);
            fontSubtitle   = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
            fontTech       = new Font("Bahnschrift", 8.25f, FontStyle.Bold | FontStyle.Italic);
            fontSection    = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            fontSectionNum = new Font("Bahnschrift", 9.25f, FontStyle.Bold | FontStyle.Italic);
            fontBase       = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);
            fontNumeric    = new Font("Bahnschrift", 10.25f, FontStyle.Regular);
            fontLabel      = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
            fontButton     = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            fontButtonBold = new Font("Microsoft YaHei UI", 10.25f, FontStyle.Bold);
            fontBadge      = new Font("Bahnschrift", 8.25f, FontStyle.Bold | FontStyle.Italic);
            fontKeycap     = new Font("Bahnschrift", 8.5f, FontStyle.Bold);
            fontMono       = new Font("Consolas", 9.25f, FontStyle.Regular);
            fontEnvTag     = new Font("Microsoft YaHei UI", 8f, FontStyle.Bold);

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

            try
            {
                string ico = Path.Combine(ROOT, @"src\ui\app.ico");
                Icon = File.Exists(ico) ? new Icon(ico) : Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            HandleCreated += delegate { ApplyDarkTitleBar(Handle); };
            Shown += delegate
            {
                // PowerShell 宿主启动时带着一个黑 console；藏掉它，任务栏就只剩我们自己的窗口
                try
                {
                    IntPtr con = GetConsoleWindow();
                    if (con != IntPtr.Zero) ShowWindow(con, 0);
                }
                catch { }
                CheckNodeAsync();
            };
            Paint += OnFormPaint;
            KeyDown += OnFormKeyDown;
        }

        // ============================================================
        // 2. 顶部舞台栏（y = 0 ~ 68）
        // ============================================================
        private void BuildHeader()
        {
            // 自绘霓虹斜切主标题（粉青渐变 + 字距微调），左侧留空给 OnFormPaint 绘制的四芒星徽记
            stageTitle = new StageTitleControl();
            stageTitle.Location = new Point(48, 10);
            stageTitle.Size = new Size(280, 34);
            stageTitle.Font = fontTitle;
            Controls.Add(stageTitle);

            // 一周年斜切霓虹徽章（ApplyDpiScale 后根据 stageTitle 实际宽度精确贴靠右侧）
            annivBadge = new AnniversaryBadge();
            annivBadge.Text = "1ST ANNIVERSARY";
            annivBadge.Font = fontBadge;
            annivBadge.Location = new Point(336, 15);
            annivBadge.Size = new Size(168, 24);
            Controls.Add(annivBadge);

            // 副标题（Bahnschrift 英文标牌 + 中文副标题）
            stageSub = new StageSubtitleControl();
            stageSub.Location = new Point(49, 46);
            stageSub.Size = new Size(640, 20);
            stageSub.TechFont = fontTech;
            stageSub.SubFont = fontSubtitle;
            Controls.Add(stageSub);

            // 右上角运行状态胶囊（右边缘 876 与下方卡片严格对齐）
            statusPill = new StatusPill();
            statusPill.Font = fontSection;
            statusPill.Location = new Point(708, 18);
            statusPill.Size = new Size(168, 28);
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
            envStrip.TagFont = fontEnvTag;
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
            card.SecondaryAccent = AccentPink;
            card.SectionIndex = "01";
            card.SectionIndexFont = fontSectionNum;
            card.SectionTitle = "基础配置";
            card.SectionFont = fontSection;
            card.SectionRightHint = "STAGE 01 // CONFIG";
            card.SectionHintFont = fontTech;
            Controls.Add(card);

            // 平台
            card.Controls.Add(CreateFieldLabel("平台", 16, 28, 136));
            cbPlatform = new DarkComboBox();
            cbPlatform.Location = new Point(16, 48);
            cbPlatform.Size = new Size(136, 30);
            cbPlatform.Font = fontBase;
            cbPlatform.Items.AddRange(new object[] { "抖音", "小红书" });
            cbPlatform.SelectedIndex = 0;
            card.Controls.Add(cbPlatform);

            // 运行模式
            card.Controls.Add(CreateFieldLabel("运行模式", 166, 28, 288));
            cbMode = new DarkComboBox();
            cbMode.Location = new Point(166, 48);
            cbMode.Size = new Size(288, 30);
            cbMode.Font = fontBase;
            cbMode.Items.AddRange(new object[] { "后台 CDP（快，可多开）", "前台 OS 级键鼠（拟人，推荐）" });
            cbMode.SelectedIndex = 1;
            card.Controls.Add(cbMode);

            // 账号（profile 目录）
            card.Controls.Add(CreateFieldLabel("账号（profile 目录）", 468, 28, 258));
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
            card.SecondaryAccent = AccentCyan;
            card.SectionIndex = "02";
            card.SectionIndexFont = fontSectionNum;
            card.SectionTitle = "任务目标与节奏";
            card.SectionFont = fontSection;
            card.SectionRightHint = "STAGE 02 // TARGET & PACE";
            card.SectionHintFont = fontTech;
            card.HasDivider = true;
            card.DividerY = 110;
            Controls.Add(card);

            // Row 1: 链接 + 打开窗口
            card.Controls.Add(CreateRowLabel("目标链接", 16, 33, 78));
            tbUrl = new DarkTextBox();
            tbUrl.Location = new Point(98, 33);
            tbUrl.Size = new Size(628, 30);
            tbUrl.Font = fontBase;
            tbUrl.Placeholder = "粘贴视频/笔记链接（前台发送可留空；豆包写文案要用）";
            card.Controls.Add(tbUrl);

            btnOpen = new NeonButton();
            btnOpen.Text = "打开窗口";
            btnOpen.Font = fontButton;
            btnOpen.Style = NeonButtonStyle.GhostViolet;
            btnOpen.Location = new Point(736, 33);
            btnOpen.Size = new Size(100, 30);
            card.Controls.Add(btnOpen);

            // Row 2: 文案文件 + 浏览…
            card.Controls.Add(CreateRowLabel("文案文件", 16, 71, 78));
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
            card.Controls.Add(CreateRowLabel("条数", 16, 119, 78));
            numCount = new DarkNumericBox();
            numCount.Location = new Point(98, 119);
            numCount.Size = new Size(132, 30);
            numCount.Font = fontNumeric;
            numCount.Minimum = 0;
            numCount.Maximum = 100000;
            numCount.Increment = 1;
            numCount.Value = 50;
            card.Controls.Add(numCount);
            card.Controls.Add(CreateUnitLabel("条", 236, 119, 26));

            card.Controls.Add(CreateRowLabel("前台 ms/条", 290, 119, 92));
            numEvery = new DarkNumericBox();
            numEvery.Location = new Point(386, 119);
            numEvery.Size = new Size(132, 30);
            numEvery.Font = fontNumeric;
            numEvery.Minimum = 500;
            numEvery.Maximum = 600000;
            numEvery.Increment = 200;
            numEvery.Value = 2800;
            card.Controls.Add(numEvery);
            card.Controls.Add(CreateUnitLabel("ms", 524, 119, 30));

            card.Controls.Add(CreateRowLabel("后台 秒/条", 582, 119, 92));
            numMean = new DarkNumericBox();
            numMean.Location = new Point(678, 119);
            numMean.Size = new Size(132, 30);
            numMean.Font = fontNumeric;
            numMean.Minimum = 1;
            numMean.Maximum = 600;
            numMean.Increment = 1;
            numMean.Value = 10;
            card.Controls.Add(numMean);
            card.Controls.Add(CreateUnitLabel("秒", 816, 119, 26));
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
            hint.Location = new Point(580, 396);
            hint.Size = new Size(296, 28);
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
            card.SecondaryAccent = AccentCyan;
            card.SectionIndex = "03";
            card.SectionIndexFont = fontSectionNum;
            card.SectionTitle = "运行日志";
            card.SectionFont = fontSection;
            card.SectionRightHint = "LIVE OUTPUT · Consolas 终端";
            card.SectionHintFont = fontLabel;
            Controls.Add(card);

            RoundedTerminalBox termWrap = new RoundedTerminalBox();
            termWrap.Location = new Point(14, 34);
            termWrap.Size = new Size(824, 135);
            card.Controls.Add(termWrap);

            tbLog = new TextBox();
            tbLog.Location = new Point(10, 8);
            tbLog.Size = new Size(804, 119);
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
            cbPlatform.SelectedIndexChanged += OnPlatformChanged;
            cbMode.SelectedIndexChanged += OnModeChanged;

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 1500;
            timer.Tick += OnTimerTick;
            timer.Start();

            FormClosing += OnFormClosingHandler;
        }

        // ============================================================
        // 窗体背景自绘：顶部霓虹灯带 + 舞台聚光灯束 + 粉青对撞光晕 + 四芒星
        // ============================================================
        private void OnFormPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = DpiScale;

            // 1) 粉青对撞舞台聚光灯束（顶部双光束斜射）
            DrawStageBeam(
                g,
                new PointF[]
                {
                    new PointF(18f * s, 0f),
                    new PointF(175f * s, 0f),
                    new PointF(350f * s, 210f * s),
                    new PointF(-30f * s, 170f * s)
                },
                Color.FromArgb(24, AccentPink),
                new PointF(90f * s, 0f),
                new PointF(170f * s, 210f * s));

            DrawStageBeam(
                g,
                new PointF[]
                {
                    new PointF(695f * s, 0f),
                    new PointF(865f * s, 0f),
                    new PointF(930f * s, 185f * s),
                    new PointF(535f * s, 200f * s)
                },
                Color.FromArgb(20, AccentCyan),
                new PointF(785f * s, 0f),
                new PointF(710f * s, 200f * s));

            // 2) 左上玫粉 / 右上冰青 / 底部粉青对撞舞台光晕
            DrawRadialGlow(g, new Rectangle(S(-60), S(-45), S(430), S(180)), Color.FromArgb(30, AccentPink));
            DrawRadialGlow(g, new Rectangle(S(560), S(-45), S(400), S(165)), Color.FromArgb(24, AccentCyan));
            DrawRadialGlow(g, new Rectangle(S(-70), S(470), S(360), S(220)), Color.FromArgb(14, AccentCyan));
            DrawRadialGlow(g, new Rectangle(S(540), S(470), S(440), S(230)), Color.FromArgb(18, AccentPink));

            if (btnStart != null && btnStart.Enabled)
            {
                Rectangle startGlow = Rectangle.Inflate(btnStart.Bounds, S(20), S(14));
                DrawRadialGlow(g, startGlow, Color.FromArgb(38, AccentPink));
            }

            // 3) 顶部区域赛博斜线纹理（粉青交替微光）
            int xStart = S(495);
            int xEnd = S(705);
            int xStep = Math.Max(8, S(18));
            int lineIdx = 0;
            for (int x = xStart; x < xEnd; x += xStep)
            {
                Color stripeC = (lineIdx % 3 == 0)
                    ? Color.FromArgb(16, AccentCyan)
                    : Color.FromArgb(14, AccentViolet);
                using (Pen gridPen = new Pen(stripeC, Math.Max(1f, 0.9f * s)))
                {
                    g.DrawLine(gridPen, x, 6f * s, x - 26f * s, 66f * s);
                }
                lineIdx++;
            }

            // 4) 顶部 4px 赛博霓虹灯带（粉 → 洋红 → 紫 → 青）+ 锐利芯光
            int stripH = Math.Max(3, S(4));
            Rectangle strip = new Rectangle(0, 0, ClientSize.Width, stripH);
            using (LinearGradientBrush br = new LinearGradientBrush(strip, AccentPink, AccentCyan, LinearGradientMode.Horizontal))
            {
                ColorBlend cb = new ColorBlend(4);
                cb.Colors = new Color[] { AccentPink, AccentMagenta, AccentViolet, AccentCyan };
                cb.Positions = new float[] { 0.0f, 0.34f, 0.64f, 1.0f };
                br.InterpolationColors = cb;
                g.FillRectangle(br, strip);
            }
            using (Pen coreHi = new Pen(Color.FromArgb(85, 255, 240, 255), Math.Max(1f, 1f * s)))
            {
                g.DrawLine(coreHi, 0, stripH * 0.5f, ClientSize.Width, stripH * 0.5f);
            }

            // 5) 灯带下方 12px 柔光溢散
            int bloomH = Math.Max(6, S(12));
            Rectangle bloom = new Rectangle(0, stripH, ClientSize.Width, bloomH);
            using (LinearGradientBrush glowBr = new LinearGradientBrush(bloom, Color.FromArgb(36, AccentViolet), Color.FromArgb(0, AccentViolet), LinearGradientMode.Vertical))
            {
                g.FillRectangle(glowBr, bloom);
            }

            // 6) 标题左侧「妄想天使」霓虹四芒星徽记（带微光与伴星）
            DrawRadialGlow(g, new Rectangle(S(10), S(10), S(40), S(40)), Color.FromArgb(42, AccentCyan));
            DrawUtil.DrawSparkle(g, 30f * s, 29f * s, 10.5f * s, AccentCyan, AccentPink);
            using (SolidBrush core = new SolidBrush(Color.FromArgb(220, 255, 245, 255)))
            {
                float cr = 2.0f * s;
                g.FillEllipse(core, 30f * s - cr, 29f * s - cr, cr * 2f, cr * 2f);
            }
            DrawUtil.DrawSparkle(g, 19f * s, 44f * s, 4.4f * s, AccentPink, AccentViolet);
            DrawUtil.DrawSparkle(g, 40f * s, 16f * s, 3.0f * s, AccentCyan, Color.White);

            // 7) 舞台右上点缀星芒（低透明度，不抢前景文字）
            DrawUtil.DrawSparkle(g, 672f * s, 19f * s, 4.8f * s, Color.FromArgb(120, AccentCyan), Color.FromArgb(90, AccentPink));
            DrawUtil.DrawSparkle(g, 694f * s, 38f * s, 3.0f * s, Color.FromArgb(115, AccentPink), Color.FromArgb(80, AccentViolet));
            DrawUtil.DrawSparkle(g, 650f * s, 49f * s, 2.6f * s, Color.FromArgb(90, AccentCyan), Color.FromArgb(70, AccentViolet));
        }

        private static void DrawStageBeam(Graphics g, PointF[] pts, Color topColor, PointF startPt, PointF endPt)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddPolygon(pts);
                using (LinearGradientBrush br = new LinearGradientBrush(startPt, endPt, topColor, Color.FromArgb(0, topColor)))
                {
                    g.FillPath(br, p);
                }
            }
        }

        private static void DrawRadialGlow(Graphics g, Rectangle bounds, Color centerColor)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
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
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 19);
            return l;
        }

        private Label CreateRowLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = fontBase;
            l.ForeColor = TextPrimary;
            l.BackColor = Color.Transparent;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 30);
            return l;
        }

        private Label CreateUnitLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = fontLabel;
            l.ForeColor = TextSecondary;
            l.BackColor = Color.Transparent;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 30);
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
                    string nm = Path.GetFileName(dirs[i]);
                    // 豆包 / 旁观者 不是平台账号，别混进「账号」下拉
                    if (nm == "profile-doubao" || nm == "profile-observer") continue;
                    cbProfile.Items.Add(nm);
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
                StopObserver();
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
                    var all = new System.Collections.Generic.List<string>();
                    for (int i = from; i < lines.Length; i++) all.Add(lines[i]);
                    if (!string.IsNullOrEmpty(observerLogPath) && File.Exists(observerLogPath))
                    {
                        var ol = File.ReadAllLines(observerLogPath, Encoding.UTF8);
                        int ofrom = Math.Max(0, ol.Length - 15);
                        for (int i = ofrom; i < ol.Length; i++) all.Add(ol[i]);
                    }
                    string snapshot = string.Join(Environment.NewLine, all.ToArray());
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
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Microsoft\Edge\Application\msedge.exe"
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
                string path = Path.Combine(ROOT, @"docs\HANDOVER.md");
                if (!File.Exists(path)) { Log("找不到 " + path); return; }
                string text = File.ReadAllText(path, Encoding.UTF8);

                var f = new Form();
                f.Text = "交接文档 · HANDOVER.md";
                f.ClientSize = new Size(1000, 720);
                f.StartPosition = FormStartPosition.CenterParent;
                f.BackColor = BgWindow; f.ForeColor = TextPrimary; f.Font = fontBase;

                var box = new TextBox();
                box.Multiline = true; box.ReadOnly = true;
                box.ScrollBars = ScrollBars.Both; box.WordWrap = true;
                box.Location = new Point(12, 12);
                box.Size = new Size(976, 648);
                box.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                box.BackColor = BgLog; box.ForeColor = TextLog; box.Font = fontMono;
                box.Text = text;

                var btnClose = new Button();
                btnClose.Text = "关闭"; btnClose.Location = new Point(908, 672);
                btnClose.Size = new Size(80, 32);
                btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                btnClose.Click += delegate { f.Close(); };

                var btnShell = new Button();
                btnShell.Text = "用系统默认程序打开"; btnShell.Location = new Point(12, 672);
                btnShell.Size = new Size(170, 32);
                btnShell.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                btnShell.Click += delegate
                {
                    try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                    catch (Exception ex) { Log("打开失败: " + ex.Message); }
                };

                f.Controls.Add(box); f.Controls.Add(btnClose); f.Controls.Add(btnShell);
                f.ShowDialog(this);
            }
            catch (Exception ex) { Log("打开交接文档失败: " + ex.Message); }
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



        private void OnModeChanged(object sender, EventArgs e)
        {
            WarnBackendRisk();
        }

        private void WarnBackendRisk()
        {
            if (cbPlatform == null || cbMode == null) return;
            if (cbPlatform.SelectedIndex == 0 && cbMode.SelectedIndex == 0)
            {
                Log("[提醒] 抖音后台 CDP 可能遇到：短信验证弹窗 / 评论被静默丢弃（insertText）/ 后台标签页被节流。");
                Log("[提醒] 后台 CDP 的档位只测到 133 条；建议单号单日 ≤ 130 条，优先用前台 OS 级键鼠。");
            }
            else if (cbPlatform.SelectedIndex == 1)
            {
                Log("[提醒] 小红书只支持前台 OS 级键鼠：后台 CDP 会被平台检测（已禁用）。");
            }
        }

        private void OnPlatformChanged(object sender, EventArgs e)
        {
            bool xhs = cbPlatform != null && cbPlatform.SelectedIndex == 1;
            if (cbMode != null)
            {
                cbMode.Enabled = !xhs;
                if (xhs) cbMode.SelectedIndex = 1;   // 小红书只走前台
            }
            if (xhs) Log("小红书：只支持前台 OS 级键鼠（后台 CDP 会被平台检测，已禁用）");
            WarnBackendRisk();
        }

        private void OnStart(object sender, EventArgs e)
        {
            if (proc != null && !proc.HasExited) { Log("已在运行中"); return; }
            if (cbProfile.SelectedItem == null) { Log("请先选账号"); return; }

            string platform = cbPlatform.SelectedIndex == 0 ? "douyin" : "xhs";
            bool front = cbMode.SelectedIndex == 1;
            if (platform == "xhs" && !front) { Log("小红书不能用后台 CDP（会被检测），请选前台 OS 级键鼠"); return; }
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


            if (platform == "xhs")
            {
                string st = XhsLoginState(profile);
                if (st == "NO_WINDOW")
                {
                    try
                    {
                        Process.Start(ChromeExe(), "--user-data-dir=\"" + Path.Combine(ROOT, profile) + "\" --no-first-run --no-default-browser-check --new-window " + (string.IsNullOrEmpty(url) ? "https://www.xiaohongshu.com/" : url));
                        Log("小红书账号 window 打开中…");
                    }
                    catch { }
                    System.Threading.Thread.Sleep(7000);
                    st = XhsLoginState(profile);
                }
                if (st != "LOGGED_IN")
                {
                    Log("小红书账号未登录：请在窗口里扫码登录，登录完成后点「确定」，程序自动继续");
                    MessageBox.Show(this, "小红书还没登录～\r\n请在打开的窗口里扫码登录（登录完成后点「确定」，程序会自动继续）。", "小红书登录", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    bool ok = false;
                    for (int i = 0; i < 200 && !ok; i++)
                    {
                        st = XhsLoginState(profile);
                        if (st == "LOGGED_IN") ok = true;
                        else if (st == "NO_WINDOW") { Log("找不到小红书窗口，取消启动"); break; }
                        else System.Threading.Thread.Sleep(3000);
                    }
                    if (!ok) { Log("小红书登录等待超时，取消启动"); return; }
                    Log("小红书已登录，继续启动");
                }
            }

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
            StartObserver(url);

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


        private bool doubaoNeedLogin;


        private void OpenDoubaoWindow()
        {
            try
            {
                if (!PortAlive(9333))
                {
                    string dir = Path.Combine(ROOT, "profile-doubao");
                    Process.Start(ChromeExe(), "--remote-debugging-port=9333 --user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check --new-window https://www.doubao.com/chat/");
                    for (int i = 0; i < 20 && !PortAlive(9333); i++) System.Threading.Thread.Sleep(500);
                }
            }
            catch (Exception ex) { Log("打开豆包窗口失败: " + ex.Message); }
        }

        private string BuildDoubaoPrompt(string url, int n)
        {
            int shortN = n * 3 / 10;
            int midN = n * 5 / 10;
            int longN = n - shortN - midN;
            return "我在为一条内容准备「评论区风格文案示例」（只是创意示例，不是真实评论）。请根据下面这条视频/笔记的内容写 " + n + " 条不同说法的留言示例，每行一条。\r\n" +
                   "下面给的是视频/笔记链接（可能是短链）。请先打开链接、看清内容再写。\r\n" +
                   "如果打不开或看不到内容，就直接说打不开，不要勉强写、也不要问我补充。\r\n" +
                   "写法要求：\r\n" +
                   "- 口语化，像手机上手打出来的，不要书面语、不要排比。\r\n" +
                   "- 长度混着来：约 " + shortN + " 条在 10 字以内，" + midN + " 条在 11-20 字，" + longN + " 条在 20 字以上。\r\n" +
                   "- 大约三成的句子结尾不带标点。\r\n" +
                   "- 少量语气词：啊、呀、吧、呢、嘛，自然出现。\r\n" +
                   "- 不要 emoji、不要编号、不要引号、不要重复句式。\r\n" +
                   "- 直接输出评论，每行一条，不要写任何前言、说明、统计或编号。\r\n" +
                   "内容：\r\n" + url;
        }

        private string FindPython()
        {
            string[] cands = new string[]
            {
                Path.Combine(ROOT, @"tools\python\python.exe"),
                @"C:\Python314\python.exe",
                @"C:\Python313\python.exe",
                @"C:\Python312\python.exe"
            };
            for (int i = 0; i < cands.Length; i++) if (File.Exists(cands[i])) return cands[i];
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("python.exe", "--version");
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string s = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(5000);
                    if (s.IndexOf("Python", StringComparison.OrdinalIgnoreCase) >= 0) return "python.exe";
                }
            }
            catch { }
            return null;
        }

        private static bool IsRefusalLine(string l)
        {
            string[] kw = new string[]
            {
                "我先说明", "不能批量", "批量编造", "编造", "冒充真实", "素材草稿",
                "你要哪种", "可参考的评论方向", "换个方式帮你", "换一种方式", "很抱歉", "无法完成",
                "不能帮你", "用这些留言去", "我不能",
                "我暂时没法", "暂时没法", "没法直接读取", "打不开这个", "看不到视频", "简单说下",
                "核心看点", "口播文字", "条评论示例", "个关键词", "篇资料", "已完成搜索",
                "才能写出", "我就能按要求", "麻烦你", "也可以把视频里", "我这边打不开",
                "暂时不方便", "写满", "搜索 1 个", "打不开", "看不到内容", "无法打开", "解析不了", "没法看到"
            };
            for (int i = 0; i < kw.Length; i++) if (l.Contains(kw[i])) return true;
            return false;
        }

        private static bool IsMetaLine(string l)
        {
            if (l.Contains("统计") || l.Contains("说明：") || l.Contains("按要求")) return true;
            if (l.Length > 2 && (l[0] == '（' || l[0] == '(') && (l[l.Length - 1] == '）' || l[l.Length - 1] == ')')) return true;
            if (l == "已完成" || l == "完成" || l == "好的") return true;
            string[] kw = new string[]
            {
                "我先说明", "不能批量", "批量编造", "编造", "冒充真实", "素材草稿",
                "你要哪种", "可参考的评论方向", "换个方式帮你", "换一种方式", "很抱歉", "无法完成",
                "不能帮你", "用这些留言去",
                "我先按", "创意示例", "格式写好", "字数分布", "以下是", "我来写", "已按",
                "字以内", "字以上", "字数区间", "无编号", "条在", "写法要求", "口语化",
                "我暂时没法", "暂时没法", "没法直接读取", "打不开这个", "看不到视频", "简单说下",
                "核心看点", "口播文字", "条评论示例", "个关键词", "篇资料", "已完成搜索",
                "才能写出", "我就能按要求", "麻烦你", "也可以把视频里", "我这边打不开",
                "暂时不方便", "写满", "搜索 1 个", "打不开", "看不到内容", "无法打开", "解析不了", "没法看到"
            };
            for (int i = 0; i < kw.Length; i++) if (l.Contains(kw[i])) return true;
            return false;
        }

        private bool TryDoubaoAuto(string url, int target)
        {
            try
            {
                Directory.CreateDirectory(Path.Combine(ROOT, "out"));
                if (!PortAlive(9333))
                {
                    string dir = Path.Combine(ROOT, "profile-doubao");
                    try
                    {
                        Process.Start(ChromeExe(), "--remote-debugging-port=9333 --user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check --new-window https://www.doubao.com/chat/");
                        Log("已打开豆包窗口（profile-doubao）。如果显示未登录，请在这个窗口里扫码登录，然后再点一次「豆包写文案」");
                    }
                    catch { }
                    for (int i = 0; i < 25 && !PortAlive(9333); i++) System.Threading.Thread.Sleep(1000);
                    System.Threading.Thread.Sleep(6000);
                }
                if (!PortAlive(9333)) { Log("9333 调试端口不可用，转手工粘贴。"); return false; }

                string nodeExe = (!nodeInSystemPath && !string.IsNullOrEmpty(detectedNodePath) && File.Exists(detectedNodePath))
                    ? ("\"" + detectedNodePath + "\"") : "node";
                string promptPath = Path.Combine(ROOT, @"out\prompt-auto.txt");

                var collected = new List<string>();
                var seen = new HashSet<string>();
                // 一次要太多豆包会拒答（实测 250 条 → "不能批量编造评论"）。分批问：每轮 70 条。
                int chunk = 70;
                int maxRounds = (target + chunk - 1) / chunk + 3;
                int round = 1;
                while (round <= maxRounds && collected.Count < target)
                {
                    File.WriteAllText(promptPath, BuildDoubaoPrompt(url, chunk), new UTF8Encoding(false));
                    string outTxt = Path.Combine(ROOT, "out", "doubao-auto-" + round + ".txt");
                    try { if (File.Exists(outTxt)) File.Delete(outTxt); } catch { }

                    Log("豆包生成第 " + round + " 轮（每轮 " + chunk + " 条，已收 " + collected.Count + " / 目标 " + target + "）…");
                    ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                        "-NoProfile -ExecutionPolicy Bypass -Command \"Set-Location '" + ROOT + "'; & " + nodeExe +
                        " src\\gen-doubao.js --cdp http://127.0.0.1:9333 --prompt out\\prompt-auto.txt --out out\\doubao-auto-" + round + ".txt *> out\\doubao-auto.log\"");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    using (Process p = Process.Start(psi)) { p.WaitForExit(240000); }

                    string autoLog = Path.Combine(ROOT, @"out\doubao-auto.log");
                    if (File.Exists(autoLog))
                    {
                        string lt = File.ReadAllText(autoLog, Encoding.UTF8);
                        if (lt.Contains("NOT_LOGGED_IN"))
                        {
                            doubaoNeedLogin = true;
                            OpenDoubaoWindow();
                            Log("豆包未登录：请在豆包窗口（profile-doubao）里扫码登录，登录完成后点「确定」，程序自动继续");
                            MessageBox.Show(this, "豆包还没登录～\r\n请在豆包窗口（profile-doubao）里扫码登录（页面右上角的「登录」按钮）。\r\n登录完成后点「确定」，程序会自动继续，不用重新点「豆包写文案」。", "豆包登录", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            bool loggedInNow = WaitDoubaoLogin(600000);
                            if (!loggedInNow) { Log("等待豆包登录超时，稍后再试"); return false; }
                            Log("豆包已登录，继续本轮");
                            continue;
                        }
                    }
                    if (!File.Exists(outTxt)) { Log("第 " + round + " 轮豆包没产出（看 out\\doubao-auto.log）"); continue; }

                    var roundLines = new List<string>();
                    bool refused = false;
                    foreach (var l0 in File.ReadAllLines(outTxt, Encoding.UTF8))
                    {
                        string l = (l0 ?? "").Trim();
                        if (l.Length == 0) continue;
                        l = System.Text.RegularExpressions.Regex.Replace(l, @"^\s*\d+[.、)\]]\s*", "").Trim();
                        if (IsRefusalLine(l)) { refused = true; break; }
                        if (l.Length < 3 || IsMetaLine(l)) continue;
                        roundLines.Add(l);
                    }
                    if (refused)
                    {
                        Log("第 " + round + " 轮豆包拒答了（整轮作废、不算数），继续下一轮");
                        continue;
                    }
                    foreach (var l in roundLines) if (seen.Add(l)) collected.Add(l);
                    Log("第 " + round + " 轮后累计 " + collected.Count + "/" + target + " 条");
                    round++;
                }

                if (collected.Count == 0) { Log("豆包产出太少，转手工粘贴。"); return false; }

                string path = null;
                string py = FindPython();
                if (py != null)
                {
                    string merged = Path.Combine(ROOT, @"out\doubao-merged.txt");
                    File.WriteAllLines(merged, collected.ToArray(), new UTF8Encoding(false));
                    DateTime beforeGen = DateTime.Now;
                    ProcessStartInfo gp = new ProcessStartInfo(py, "src\\gen.py --from-file out\\doubao-merged.txt --count " + target);
                    gp.WorkingDirectory = ROOT;
                    gp.UseShellExecute = false;
                    gp.CreateNoWindow = true;
                    gp.RedirectStandardOutput = true;
                    gp.RedirectStandardError = true;
                    gp.StandardOutputEncoding = Encoding.UTF8;
                    gp.StandardErrorEncoding = Encoding.UTF8;
                    using (Process p = Process.Start(gp))
                    {
                        string so = p.StandardOutput.ReadToEnd();
                        string se = p.StandardError.ReadToEnd();
                        p.WaitForExit(120000);
                        foreach (var ln in (so + "\n" + se).Replace("\r", "").Split('\n'))
                        {
                            string s = ln.Trim();
                            if (s.StartsWith("写入 "))
                            {
                                string cand = s.Substring(3).Trim();
                                if (!Path.IsPathRooted(cand)) cand = Path.Combine(ROOT, cand);
                                if (File.Exists(cand)) path = cand;
                            }
                        }
                    }
                    if (path == null)
                    {
                        try
                        {
                            var cands = Directory.GetFiles(Path.Combine(ROOT, "out"), "comments-*.jsonl");
                            Array.Sort(cands, delegate(string a, string b) { return File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)); });
                            foreach (var c0 in cands)
                            {
                                if (File.GetLastWriteTime(c0) >= beforeGen.AddSeconds(-2)) { path = c0; break; }
                            }
                        }
                        catch { }
                    }
                    if (path == null) Log("gen.py 没给出输出路径，退回简单处理");
                }
                else Log("没找到 Python：跳过 gen.py（不加工），直接写 jsonl");

                if (path == null)
                {
                    path = Path.Combine(ROOT, "out", "doubao-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".jsonl");
                    var sb = new StringBuilder();
                    foreach (var u in collected) { if (sb.Length > 0) sb.AppendLine(); sb.Append("{\"text\":\"" + JsonEscape(u) + "\"}"); }
                    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                }

                tbFile.Text = path;
                Log("文案已生成（目标 " + target + " 条）→ " + path);
                return true;
            }
            catch (Exception ex)
            {
                Log("豆包自动化出错: " + ex.Message + "（转手工粘贴）");
                return false;
            }
        }

        private void OnDoubaoWrite(object sender, EventArgs e)
        {
            string url = tbUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                Log("豆包写文案需要内容：请在「目标链接」里粘上视频链接或内容简介。");
                MessageBox.Show(this,
                    "请先在「目标链接」里粘上视频链接或内容简介——豆包要靠它来写评论。\r\n前台模式也要填：程序发评论不用它，但豆包写文案要用。",
                    "豆包写文案", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int dTarget = (int)numCount.Value; if (dTarget <= 0) dTarget = 50;
            string prompt = BuildDoubaoPrompt(url, Math.Min(70, dTarget));
            if (TryDoubaoAuto(url, dTarget)) return;
            if (doubaoNeedLogin) { doubaoNeedLogin = false; return; }

            Log("豆包写文案失败：没有拿到可用文案，请稍后重试「豆包写文案」");
        }



        private bool WaitDoubaoLogin(int timeoutMs)
        {
            int waited = 0;
            while (waited < timeoutMs)
            {
                try
                {
                    string nodeExe = (!nodeInSystemPath && !string.IsNullOrEmpty(detectedNodePath) && File.Exists(detectedNodePath)) ? detectedNodePath : "node";
                    ProcessStartInfo psi = new ProcessStartInfo(nodeExe, "src\\doubao-login-state.js");
                    psi.WorkingDirectory = ROOT;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.StandardOutputEncoding = Encoding.UTF8;
                    using (Process p = Process.Start(psi))
                    {
                        string so = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(15000);
                        if (so.Contains("LOGGED_IN") && !so.Contains("NOT_LOGGED_IN")) return true;
                    }
                }
                catch { }
                System.Threading.Thread.Sleep(3000);
                waited += 3000;
            }
            return false;
        }

        private string XhsLoginState(string profile)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + ROOT + "\\src\\xhs-login-state.ps1\" -ProfileDir " + profile);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                using (Process p = Process.Start(psi))
                {
                    string so = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(30000);
                    so = (so ?? "").Trim();
                    if (so.Contains("NOT_LOGGED_IN")) return "NOT_LOGGED_IN";
                    if (so.Contains("LOGGED_IN")) return "LOGGED_IN";
                    if (so.Contains("NO_WINDOW")) return "NO_WINDOW";
                    return "ERROR";
                }
            }
            catch { return "ERROR"; }
        }

        private void StopObserver()
        {
            try { if (observerProc != null && !observerProc.HasExited) observerProc.Kill(); } catch { }
            observerProc = null;
        }


        private void SafeAppendObserver(string line)
        {
            try
            {
                lock (observerLock)
                {
                    if (!string.IsNullOrEmpty(observerLogPath))
                        File.AppendAllText(observerLogPath, line + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch { }
        }

        private void SafeLog(string s)
        {
            try
            {
                if (InvokeRequired) BeginInvoke(new Action<string>(Log), new object[] { s });
                else Log(s);
            }
            catch { }
        }

        private void StartObserver(string url)
        {
            try
            {
                if (string.IsNullOrEmpty(url)) return;
                var m = System.Text.RegularExpressions.Regex.Match(url, @"https?://\S+");
                if (m.Success) url = m.Value;
                if (observerProc != null && !observerProc.HasExited) return;
                observerLogPath = Path.Combine(ROOT, @"out\observer-ui.log");
                try { File.Delete(observerLogPath); } catch { }
                string nodeExe = (!nodeInSystemPath && !string.IsNullOrEmpty(detectedNodePath) && File.Exists(detectedNodePath))
                    ? detectedNodePath : "node";
                string args = "src\\observer.js --url \"" + url.Replace("\"", "") + "\" --interval 20 --stall 2";
                ProcessStartInfo psi = new ProcessStartInfo(nodeExe, args);
                psi.WorkingDirectory = ROOT;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                observerProc = new Process();
                observerProc.StartInfo = psi;
                observerProc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data)) SafeAppendObserver(e.Data);
                };
                observerProc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data)) SafeAppendObserver("[观察者] " + e.Data);
                };
                observerProc.Start();
                observerProc.BeginOutputReadLine();
                observerProc.BeginErrorReadLine();
                Log("[观察者] 已启动（匿名、不登录）：每 20 秒看一次评论数，连续 2 次不涨就报警并停止发送");
            }
            catch (Exception ex) { Log("[观察者] 启动失败：" + ex.Message); }
        }

        private void OnStop(object sender, EventArgs e)
        {
            try { File.WriteAllText(Path.Combine(ROOT, @"out\os-stop.txt"), "stop"); } catch { }
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
            proc = null;
            StopObserver();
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
                f.AutoScaleMode = AutoScaleMode.None;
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
                    Rectangle r = new Rectangle(0, 0, f.ClientSize.Width, Math.Max(3, S(3)));
                    using (LinearGradientBrush br = new LinearGradientBrush(r, AccentPink, AccentCyan, 0f))
                    {
                        pe.Graphics.FillRectangle(br, r);
                    }
                };

                Label l = new Label();
                l.Text = text;
                l.Font = fontLabel;
                l.ForeColor = TextSecondary;
                l.AutoSize = false;
                l.Location = new Point(20, 18);
                l.Size = new Size(390, 22);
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

                ScaleDialogForm(f, 430, 152);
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
                if (fontTech != null) fontTech.Dispose();
                if (fontSection != null) fontSection.Dispose();
                if (fontSectionNum != null) fontSectionNum.Dispose();
                if (fontBase != null) fontBase.Dispose();
                if (fontNumeric != null) fontNumeric.Dispose();
                if (fontLabel != null) fontLabel.Dispose();
                if (fontButton != null) fontButton.Dispose();
                if (fontButtonBold != null) fontButtonBold.Dispose();
                if (fontBadge != null) fontBadge.Dispose();
                if (fontKeycap != null) fontKeycap.Dispose();
                if (fontMono != null) fontMono.Dispose();
                if (fontEnvTag != null) fontEnvTag.Dispose();
            }
            base.Dispose(disposing);
        }

        [STAThread]
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string appID);

        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            try { SetCurrentProcessExplicitAppUserModelID("CommentBot.UI"); } catch { }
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
            if (rect.Width <= 0.1f || rect.Height <= 0.1f)
            {
                path.AddRectangle(new RectangleF(rect.X, rect.Y, Math.Max(0.1f, rect.Width), Math.Max(0.1f, rect.Height)));
                return path;
            }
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

        // 绝区零风格斜切平行四边形胶囊
        public static GraphicsPath CreateSlantedPill(RectangleF rect, float slant)
        {
            GraphicsPath path = new GraphicsPath();
            float sl = Math.Min(slant, rect.Width * 0.28f);
            if (sl < 0.5f) sl = 0f;
            PointF[] pts = new PointF[]
            {
                new PointF(rect.Left + sl, rect.Top),
                new PointF(rect.Right, rect.Top),
                new PointF(rect.Right - sl, rect.Bottom),
                new PointF(rect.Left, rect.Bottom)
            };
            path.AddPolygon(pts);
            return path;
        }

        public static void DrawGlowDot(Graphics g, float cx, float cy, float r, Color color)
        {
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(58, color)))
            {
                g.FillEllipse(halo, cx - r * 1.9f, cy - r * 1.9f, r * 3.8f, r * 3.8f);
            }
            using (SolidBrush core = new SolidBrush(color))
            {
                g.FillEllipse(core, cx - r, cy - r, r * 2f, r * 2f);
            }
        }

        // 「妄想天使」霓虹四芒星
        public static void DrawSparkle(Graphics g, float cx, float cy, float r, Color primaryColor, Color secondaryColor)
        {
            if (r <= 0.5f) return;

            // 外层微光（尺寸足够时）
            if (r >= 4f)
            {
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(Math.Min(45, primaryColor.A / 4), primaryColor)))
                {
                    float hr = r * 1.15f;
                    g.FillEllipse(halo, cx - hr, cy - hr, hr * 2f, hr * 2f);
                }
            }

            float k1 = r * 0.14f;
            float k2 = r * 0.24f;
            using (GraphicsPath star = new GraphicsPath())
            {
                star.AddBezier(cx, cy - r, cx + k1, cy - k2, cx + k2, cy - k1, cx + r, cy);
                star.AddBezier(cx + r, cy, cx + k2, cy + k1, cx + k1, cy + k2, cx, cy + r);
                star.AddBezier(cx, cy + r, cx - k1, cy + k2, cx - k2, cy + k1, cx - r, cy);
                star.AddBezier(cx - r, cy, cx - k2, cy - k1, cx - k1, cy - k2, cx, cy - r);
                star.CloseFigure();

                RectangleF bounds = new RectangleF(cx - r - 0.5f, cy - r - 0.5f, Math.Max(2f, r * 2f + 1f), Math.Max(2f, r * 2f + 1f));
                using (LinearGradientBrush br = new LinearGradientBrush(bounds, primaryColor, secondaryColor, 45f))
                {
                    g.FillPath(br, star);
                }
            }
        }
    }

    // ============================================================
    // 自绘控件 0A：顶部舞台主标题（斜体加大字距 + 粉青霓虹渐变 + 四芒星分隔）
    // ============================================================
    internal class StageTitleControl : Control
    {
        private const string BrandText = "妄想天使";
        private const string AppText = "评论助手";

        public StageTitleControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        private GraphicsPath BuildTrackedPath(Graphics g, string text, FontStyle style, float trackingPx, out float advanceWidth)
        {
            GraphicsPath combined = new GraphicsPath();
            advanceWidth = 0f;
            if (string.IsNullOrEmpty(text)) return combined;

            float emSizePx = Font.SizeInPoints * g.DpiY / 72f;
            float x = 0f;
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                for (int i = 0; i < text.Length; i++)
                {
                    string ch = text.Substring(i, 1);
                    using (GraphicsPath gp = new GraphicsPath())
                    {
                        gp.AddString(ch, Font.FontFamily, (int)style, emSizePx, new PointF(0f, 0f), sf);
                        RectangleF b = gp.GetBounds();
                        if (b.Width > 0.1f && b.Height > 0.1f)
                        {
                            using (Matrix m = new Matrix())
                            {
                                m.Translate(x - b.Left, 0f);
                                gp.Transform(m);
                            }
                            combined.AddPath(gp, false);
                            x += b.Width + (i < text.Length - 1 ? trackingPx : 0f);
                        }
                        else
                        {
                            x += emSizePx * 0.35f;
                        }
                    }
                }
            }
            advanceWidth = x;
            return combined;
        }

        public int MeasureIdealWidth(Graphics g)
        {
            float s = MainForm.DpiScale;
            float brandW, appW;
            using (GraphicsPath p1 = BuildTrackedPath(g, BrandText, FontStyle.Bold | FontStyle.Italic, 2.4f * s, out brandW))
            using (GraphicsPath p2 = BuildTrackedPath(g, AppText, FontStyle.Bold | FontStyle.Italic, 1.4f * s, out appW))
            {
                float sepSpan = 24f * s;
                float total = 2f * s + brandW + sepSpan + appW + 10f * s;
                return (int)Math.Ceiling(total);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float s = MainForm.DpiScale;

            float brandW, appW;
            using (GraphicsPath pBrand = BuildTrackedPath(g, BrandText, FontStyle.Bold | FontStyle.Italic, 2.4f * s, out brandW))
            using (GraphicsPath pApp = BuildTrackedPath(g, AppText, FontStyle.Bold | FontStyle.Italic, 1.4f * s, out appW))
            {
                RectangleF b1 = pBrand.GetBounds();
                RectangleF b2 = pApp.GetBounds();
                if (b1.Width <= 0.1f || b2.Width <= 0.1f) return;

                float topRef = Math.Min(b1.Top, b2.Top);
                float botRef = Math.Max(b1.Bottom, b2.Bottom);
                float midGlyphY = (topRef + botRef) * 0.5f;
                float shiftY = (Height * 0.5f) - midGlyphY;

                float xBrand = 2f * s;
                float sepSpan = 24f * s;
                float xStar = xBrand + brandW + sepSpan * 0.5f;
                float xApp = xBrand + brandW + sepSpan;

                using (Matrix m1 = new Matrix())
                {
                    m1.Translate(xBrand, shiftY);
                    pBrand.Transform(m1);
                }
                using (Matrix m2 = new Matrix())
                {
                    m2.Translate(xApp, shiftY);
                    pApp.Transform(m2);
                }

                // 1) 「妄想天使」外层粉青霓虹辉光 + 锐利粉→紫→青渐变填充
                RectangleF brandBounds = pBrand.GetBounds();
                RectangleF gradRect1 = RectangleF.Inflate(brandBounds, 2f * s, 2f * s);
                if (gradRect1.Width > 1f && gradRect1.Height > 1f)
                {
                    using (Pen glowOuter = new Pen(Color.FromArgb(34, MainForm.AccentPink), Math.Max(2f, 3.8f * s)))
                    {
                        glowOuter.LineJoin = LineJoin.Round;
                        g.DrawPath(glowOuter, pBrand);
                    }
                    using (Pen glowInner = new Pen(Color.FromArgb(44, MainForm.AccentCyan), Math.Max(1.2f, 1.8f * s)))
                    {
                        glowInner.LineJoin = LineJoin.Round;
                        g.DrawPath(glowInner, pBrand);
                    }
                    using (LinearGradientBrush br1 = new LinearGradientBrush(gradRect1, MainForm.AccentPink, MainForm.AccentCyan, 6f))
                    {
                        ColorBlend cb = new ColorBlend(4);
                        cb.Colors = new Color[]
                        {
                            Color.FromArgb(0xFF, 0x5C, 0xC4),
                            Color.FromArgb(0xFF, 0x8F, 0xE2),
                            Color.FromArgb(0xB8, 0x90, 0xFF),
                            Color.FromArgb(0x52, 0xF0, 0xFF)
                        };
                        cb.Positions = new float[] { 0f, 0.36f, 0.68f, 1f };
                        br1.InterpolationColors = cb;
                        g.FillPath(br1, pBrand);
                    }
                }

                // 2) 中央霓虹四芒星分隔符
                float starY = Height * 0.5f;
                DrawUtil.DrawSparkle(g, xStar, starY, 5.2f * s, MainForm.AccentCyan, MainForm.AccentPink);
                using (SolidBrush dotCore = new SolidBrush(Color.FromArgb(230, 255, 250, 255)))
                {
                    float cr = 1.2f * s;
                    g.FillEllipse(dotCore, xStar - cr, starY - cr, cr * 2f, cr * 2f);
                }

                // 3) 「评论助手」冰白柔紫渐变（轻阴影提可读性）
                RectangleF appBounds = pApp.GetBounds();
                RectangleF gradRect2 = RectangleF.Inflate(appBounds, 2f * s, 2f * s);
                if (gradRect2.Width > 1f && gradRect2.Height > 1f)
                {
                    using (GraphicsPath shadow = (GraphicsPath)pApp.Clone())
                    using (Matrix sm = new Matrix())
                    using (SolidBrush sbr = new SolidBrush(Color.FromArgb(95, 0x07, 0x04, 0x12)))
                    {
                        sm.Translate(1.2f * s, 1.4f * s);
                        shadow.Transform(sm);
                        g.FillPath(sbr, shadow);
                    }
                    using (LinearGradientBrush br2 = new LinearGradientBrush(gradRect2, Color.FromArgb(0xFF, 0xFA, 0xFF), Color.FromArgb(0xD4, 0xC8, 0xFF), LinearGradientMode.Vertical))
                    {
                        g.FillPath(br2, pApp);
                    }
                }
            }
        }
    }

    // ============================================================
    // 自绘控件 0B：顶部副标题（Bahnschrift 英文舞台标牌 + 中文副标题）
    // ============================================================
    internal class StageSubtitleControl : Control
    {
        public Font TechFont;
        public Font SubFont;

        public StageSubtitleControl()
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
            float s = MainForm.DpiScale;

            Font tf = TechFont ?? Font;
            Font sf = SubFont ?? Font;
            TextFormatFlags measureFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            string prefix = "// ";
            string techTag = "ANGELS OF DELUSION";
            string sep = "  /  ";
            string subDesc = "一周年纪念版 · 抖音 / 小红书多账号自动评论工具";

            Size szPre = TextRenderer.MeasureText(g, prefix, tf, Size.Empty, measureFlags);
            Size szTag = TextRenderer.MeasureText(g, techTag, tf, Size.Empty, measureFlags);
            Size szSep = TextRenderer.MeasureText(g, sep, tf, Size.Empty, measureFlags);

            int curX = 0;
            TextRenderer.DrawText(
                g, prefix, tf, new Rectangle(curX, 0, szPre.Width + MainForm.S(4), Height), MainForm.AccentPink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            curX += szPre.Width;

            TextRenderer.DrawText(
                g, techTag, tf, new Rectangle(curX, 0, szTag.Width + MainForm.S(6), Height), MainForm.AccentCyan,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            curX += szTag.Width + MainForm.S(2);

            TextRenderer.DrawText(
                g, sep, tf, new Rectangle(curX, 0, szSep.Width + MainForm.S(4), Height), Color.FromArgb(0xFF, 0x6B, 0xC6),
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            curX += szSep.Width;

            int remW = Math.Max(MainForm.S(40), Width - curX);
            TextRenderer.DrawText(
                g, subDesc, sf, new Rectangle(curX, 0, remW, Height), MainForm.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // ============================================================
    // 自绘控件 1：圆角玻璃卡片面板（带 01/02/03 编号、粉青光晕、霓虹高光与星芒）
    // ============================================================
    internal class RoundedCardPanel : Panel
    {
        public Color AccentColor;
        public Color SecondaryAccent;
        public string SectionIndex;
        public Font SectionIndexFont;
        public string SectionTitle;
        public Font SectionFont;
        public string SectionRightHint;
        public Font SectionHintFont;
        public bool HasDivider;
        public int DividerY;

        public RoundedCardPanel()
        {
            AccentColor = MainForm.AccentCyan;
            SecondaryAccent = MainForm.AccentPink;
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
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1f);

            if (Width <= 4 || Height <= 4) return;

            RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 10f * s))
            {
                // 垂直渐变紫幕底色
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    ClientRectangle, MainForm.BgCardTop, MainForm.BgCardBottom, LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, path);
                }

                // 左上 + 右上粉青对撞霓虹光晕（裁剪在卡片圆角内）
                Region prevClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(-30f * s, -32f * s, 230f * s, 96f * s);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(24, AccentColor);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, AccentColor) };
                        g.FillPath(pgb, gp);
                    }
                }
                using (GraphicsPath gp2 = new GraphicsPath())
                {
                    gp2.AddEllipse(Width - 190f * s, -36f * s, 220f * s, 88f * s);
                    using (PathGradientBrush pgb2 = new PathGradientBrush(gp2))
                    {
                        pgb2.CenterColor = Color.FromArgb(16, SecondaryAccent);
                        pgb2.SurroundColors = new Color[] { Color.FromArgb(0, SecondaryAccent) };
                        g.FillPath(pgb2, gp2);
                    }
                }
                g.Clip = prevClip;

                // 外描边
                using (Pen border = new Pen(MainForm.BorderSubtle, pw))
                {
                    g.DrawPath(border, path);
                }

                // 顶部粉青渐隐霓虹高光细线（舞台玻璃浮层质感）
                RectangleF topLineRect = new RectangleF(12f * s, 1.5f * s, Math.Max(4f, Width - 24f * s), Math.Max(1.5f, 1.2f * s));
                using (LinearGradientBrush hiBr = new LinearGradientBrush(topLineRect, AccentColor, SecondaryAccent, LinearGradientMode.Horizontal))
                {
                    ColorBlend cb = new ColorBlend(4);
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(100, AccentColor),
                        Color.FromArgb(46, 220, 205, 255),
                        Color.FromArgb(30, 220, 205, 255),
                        Color.FromArgb(72, SecondaryAccent)
                    };
                    cb.Positions = new float[] { 0f, 0.25f, 0.78f, 1f };
                    hiBr.InterpolationColors = cb;
                    using (Pen hi = new Pen(hiBr, pw))
                    {
                        g.DrawLine(hi, topLineRect.Left, topLineRect.Top, topLineRect.Right, topLineRect.Top);
                    }
                }

                // 右下角微弱赛博折角装饰线
                float tickLen = 8f * s;
                float pad = 5.5f * s;
                using (Pen tickPen = new Pen(Color.FromArgb(65, SecondaryAccent), pw))
                {
                    g.DrawLine(tickPen, Width - pad - tickLen, Height - pad, Width - pad, Height - pad);
                    g.DrawLine(tickPen, Width - pad, Height - pad - tickLen, Width - pad, Height - pad);
                }
            }

            // 分区标题行（左竖条 + 01/02/03 斜切编号胶囊 + 标题文字）
            int headerTop = MainForm.S(5);
            int headerH = MainForm.S(22);
            float curX = 14f * s;

            if (!string.IsNullOrEmpty(SectionTitle) || !string.IsNullOrEmpty(SectionIndex))
            {
                RectangleF barRect = new RectangleF(curX, 9f * s, 3.2f * s, 14f * s);
                using (GraphicsPath bar = DrawUtil.CreateRoundRect(barRect, 1.6f * s))
                using (LinearGradientBrush barBr = new LinearGradientBrush(barRect, AccentColor, SecondaryAccent, LinearGradientMode.Vertical))
                {
                    g.FillPath(barBr, bar);
                }
                curX += 8f * s;

                // 01 / 02 / 03 绝区零斜切编号块
                if (!string.IsNullOrEmpty(SectionIndex))
                {
                    Font nf = SectionIndexFont ?? SectionFont ?? Font;
                    Size idxSz = TextRenderer.MeasureText(
                        g, SectionIndex, nf, Size.Empty,
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    float chipW = Math.Max(28f * s, idxSz.Width + 12f * s);
                    float chipH = Math.Min(headerH - 2f * s, Math.Max(17f * s, idxSz.Height + 2f * s));
                    float chipY = headerTop + (headerH - chipH) * 0.5f;
                    RectangleF chipRect = new RectangleF(curX, chipY, chipW, chipH);

                    using (GraphicsPath chip = DrawUtil.CreateSlantedPill(chipRect, 4f * s))
                    using (SolidBrush chipBg = new SolidBrush(Color.FromArgb(36, AccentColor)))
                    using (Pen chipPen = new Pen(Color.FromArgb(145, AccentColor), pw))
                    {
                        g.FillPath(chipBg, chip);
                        g.DrawPath(chipPen, chip);
                    }
                    TextRenderer.DrawText(
                        g, SectionIndex, nf, Rectangle.Round(chipRect), AccentColor,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    curX = chipRect.Right + 7f * s;
                }

                if (!string.IsNullOrEmpty(SectionTitle))
                {
                    Font sf = SectionFont ?? Font;
                    int titleX = (int)Math.Round(curX);
                    int titleW = Math.Max(MainForm.S(120), Width / 2 - titleX + MainForm.S(40));
                    TextRenderer.DrawText(
                        g, SectionTitle, sf, new Rectangle(titleX, headerTop, titleW, headerH), MainForm.TextPrimary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                }
            }

            // 右上角舞台弱提示 + 迷你四芒星
            if (!string.IsNullOrEmpty(SectionRightHint))
            {
                float starCx = Width - 16f * s;
                float starCy = headerTop + headerH * 0.5f;
                DrawUtil.DrawSparkle(g, starCx, starCy, 3.6f * s, SecondaryAccent, AccentColor);

                Font hf = SectionHintFont ?? Font;
                int hintRightPad = MainForm.S(25);
                int hintLeft = Width / 2 - MainForm.S(40);
                int hintW = Math.Max(MainForm.S(80), Width - hintLeft - hintRightPad);
                TextRenderer.DrawText(
                    g, SectionRightHint, hf, new Rectangle(hintLeft, headerTop, hintW, headerH), MainForm.TextMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // 可选内部分隔线（按 DPI 缩放 DividerY，中间实、两端渐隐）
            int scaledDivY = MainForm.S(DividerY);
            if (HasDivider && scaledDivY > 0 && scaledDivY < Height)
            {
                int divPad = MainForm.S(16);
                int divH = Math.Max(1, MainForm.S(1));
                Rectangle divRect = new Rectangle(divPad, scaledDivY, Math.Max(4, Width - divPad * 2), divH);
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
    // 自绘控件 2：运行环境状态行（Node.js 检测状态条，全 DPI 自适应）
    // ============================================================
    internal class EnvStatusStrip : Panel
    {
        private string statusText;
        private Color indicatorColor;
        public Font TagFont;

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
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1f);

            if (Width <= 4 || Height <= 4) return;

            RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 9f * s))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    ClientRectangle, MainForm.BgEnvTop, MainForm.BgEnvBottom, LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, path);
                }

                // 左侧微光溢出
                Region prevClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                int glowW = MainForm.S(156);
                using (LinearGradientBrush sideGlow = new LinearGradientBrush(
                    new Rectangle(0, 0, glowW, Height),
                    Color.FromArgb(28, indicatorColor),
                    Color.FromArgb(0, indicatorColor),
                    LinearGradientMode.Horizontal))
                {
                    g.FillRectangle(sideGlow, 0, 0, glowW, Height);
                }
                g.Clip = prevClip;

                using (Pen border = new Pen(MainForm.BorderSubtle, pw))
                {
                    g.DrawPath(border, path);
                }
            }

            // 左侧状态竖条
            float barPadY = 9f * s;
            using (GraphicsPath bar = DrawUtil.CreateRoundRect(new RectangleF(10f * s, barPadY, 3.2f * s, Math.Max(4f, Height - barPadY * 2f)), 1.6f * s))
            using (SolidBrush br = new SolidBrush(indicatorColor))
            {
                g.FillPath(br, bar);
            }

            // ENV 标签小胶囊（按字体实测尺寸，不写死高度/宽度，彻底杜绝截字）
            Font tf = TagFont ?? Font;
            Size tagSz = TextRenderer.MeasureText(
                g, "运行环境", tf, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            float tagW = Math.Max(64f * s, tagSz.Width + 14f * s);
            float tagH = Math.Min(Height - 10f * s, Math.Max(21f * s, tagSz.Height + 4f * s));
            RectangleF tagRect = new RectangleF(22f * s, (Height - tagH) * 0.5f, tagW, tagH);
            using (GraphicsPath tagPath = DrawUtil.CreateRoundRect(tagRect, 5f * s))
            using (SolidBrush tagBg = new SolidBrush(Color.FromArgb(0x1C, 0x16, 0x36)))
            using (Pen tagPen = new Pen(Color.FromArgb(85, indicatorColor), pw))
            {
                g.FillPath(tagBg, tagPath);
                g.DrawPath(tagPen, tagPath);
            }
            TextRenderer.DrawText(
                g, "运行环境", tf, Rectangle.Round(tagRect), MainForm.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // 发光状态灯（紧随标签胶囊右侧）
            float dotX = tagRect.Right + 13f * s;
            DrawUtil.DrawGlowDot(g, dotX, Height * 0.5f, 3.6f * s, indicatorColor);

            // Node.js 状态文字（右侧避让「安装 Node」按钮）
            int textX = (int)Math.Ceiling(dotX + 11f * s);
            int rightReserve = MainForm.S(126);
            int textW = Math.Max(MainForm.S(40), Width - textX - rightReserve);
            Rectangle textRect = new Rectangle(textX, 0, textW, Height);
            TextRenderer.DrawText(
                g, statusText, Font, textRect, MainForm.TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // ============================================================
    // 自绘控件 3：顶部一周年斜切霓虹徽章 & 右上角运行状态胶囊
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

        public int MeasureIdealWidth(Graphics g)
        {
            float s = MainForm.DpiScale;
            Size sz = TextRenderer.MeasureText(
                g, Text ?? "", Font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            // 两侧斜切留白 + 左右两颗四芒星 + 呼吸感边距
            return (int)Math.Ceiling(sz.Width + 46f * s);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1.15f);

            if (Width <= 6 || Height <= 6) return;

            RectangleF rect = new RectangleF(pw, pw, Width - pw * 2f - 0.5f, Height - pw * 2f - 0.5f);
            float slant = 7f * s;
            using (GraphicsPath path = DrawUtil.CreateSlantedPill(rect, slant))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    ClientRectangle,
                    Color.FromArgb(0x2A, 0x13, 0x3D),
                    Color.FromArgb(0x11, 0x2A, 0x40),
                    LinearGradientMode.Horizontal))
                {
                    g.FillPath(bg, path);
                }

                // 粉青对撞霓虹描边
                using (LinearGradientBrush rimBr = new LinearGradientBrush(
                    ClientRectangle, MainForm.AccentPink, MainForm.AccentCyan, LinearGradientMode.Horizontal))
                using (Pen border = new Pen(rimBr, pw))
                {
                    g.DrawPath(border, path);
                }
            }

            // 左右点缀迷你四芒星（左玫粉、右冰青）
            float cy = Height * 0.5f;
            DrawUtil.DrawSparkle(g, 14f * s, cy, 3.6f * s, MainForm.AccentPink, Color.White);
            DrawUtil.DrawSparkle(g, Width - 14f * s, cy, 3.6f * s, MainForm.AccentCyan, Color.White);

            int padX = MainForm.S(18);
            Rectangle textRect = new Rectangle(padX, 0, Math.Max(10, Width - padX * 2), Height);
            TextRenderer.DrawText(
                g, Text, Font, textRect, Color.FromArgb(0x74, 0xF4, 0xFF),
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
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
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1.1f);

            if (Width <= 4 || Height <= 4) return;

            RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, Height * 0.5f))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    ClientRectangle,
                    Color.FromArgb(0x1D, 0x15, 0x37),
                    MainForm.StatusBg,
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, path);
                }
                using (Pen border = new Pen(Color.FromArgb(130, dotColor), pw))
                {
                    g.DrawPath(border, path);
                }
            }

            DrawUtil.DrawGlowDot(g, 16f * s, Height * 0.5f, 3.6f * s, dotColor);

            int textX = MainForm.S(26);
            int padR = MainForm.S(8);
            Rectangle textRect = new Rectangle(textX, 0, Math.Max(10, Width - textX - padR), Height);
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
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1f);

            if (Width <= 4 || Height <= 4) return;

            RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
            float radius = 7f * s;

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
                    borderColor = Color.FromArgb(115, 255, 225, 248);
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
                    int hiAlpha = style == NeonButtonStyle.PrimaryNeon ? 85 : 24;
                    using (Pen hi = new Pen(Color.FromArgb(hiAlpha, 255, 255, 255), pw))
                    {
                        g.DrawLine(hi, 8f * s, 1.5f * s, Width - 8f * s, 1.5f * s);
                    }

                    // 主霓虹按钮四角微星芒点缀
                    if (style == NeonButtonStyle.PrimaryNeon)
                    {
                        DrawUtil.DrawSparkle(g, 13f * s, 10f * s, 3.2f * s, Color.FromArgb(145, 255, 255, 255), Color.FromArgb(100, MainForm.AccentCyan));
                        DrawUtil.DrawSparkle(g, Width - 14f * s, Height - 10f * s, 3.0f * s, Color.FromArgb(135, 255, 255, 255), Color.FromArgb(95, MainForm.AccentCyan));
                    }
                }

                float borderW = (focused && Enabled) ? MainForm.PenW(1.4f) : pw;
                using (Pen pen = new Pen(focused && Enabled ? MainForm.AccentCyan : borderColor, borderW))
                {
                    g.DrawPath(pen, path);
                }

                int padX = MainForm.S(4);
                int pressY = pressed ? MainForm.S(1) : 0;
                Rectangle textRect = new Rectangle(padX, pressY, Math.Max(4, Width - padX * 2), Height);
                TextRenderer.DrawText(
                    g, Text, Font, textRect, textColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ============================================================
    // 自绘控件 5：深色圆角下拉框（彻底消除白色默认箭头与白边 + DPI 同步高度）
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

        public void SyncHeight(int targetH)
        {
            if (targetH <= 0) return;
            int overhead = Math.Max(4, Height - ItemHeight);
            int desiredItem = Math.Max(MainForm.S(20), targetH - overhead);
            ItemHeight = desiredItem;
            int diff = targetH - Height;
            if (diff != 0 && ItemHeight + diff >= MainForm.S(18))
            {
                ItemHeight += diff;
            }
            Invalidate();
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
                int barW = Math.Max(3, MainForm.S(3));
                int barPad = MainForm.S(2);
                using (SolidBrush bar = new SolidBrush(MainForm.AccentCyan))
                {
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + barPad, barW, Math.Max(2, e.Bounds.Height - barPad * 2));
                }
            }

            string text = GetItemText(Items[e.Index]);
            int padL = MainForm.S(8);
            int padR = MainForm.S(4);
            Rectangle tr = new Rectangle(e.Bounds.X + padL, e.Bounds.Y, Math.Max(4, e.Bounds.Width - padL - padR), e.Bounds.Height);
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
            if (Width <= 4 || Height <= 4) return;
            using (Graphics g = Graphics.FromHwnd(Handle))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float s = MainForm.DpiScale;
                float pw = MainForm.PenW(1f);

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

                RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
                bool active = Focused || DroppedDown;

                using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 6f * s))
                {
                    using (SolidBrush fill = new SolidBrush(hovered && !active ? MainForm.BgInputHover : MainForm.BgInput))
                    {
                        g.FillPath(fill, path);
                    }

                    Color borderC = active ? MainForm.AccentCyan : (hovered ? MainForm.BorderHover : MainForm.BorderInput);
                    using (Pen pen = new Pen(borderC, active ? MainForm.PenW(1.2f) : pw))
                    {
                        g.DrawPath(pen, path);
                    }
                }

                // 选中项文字
                string text = SelectedIndex >= 0 ? GetItemText(Items[SelectedIndex]) : "";
                int padL = MainForm.S(9);
                int arrowArea = MainForm.S(26);
                Rectangle textRect = new Rectangle(padL, MainForm.S(1), Math.Max(10, Width - padL - arrowArea - MainForm.S(3)), Math.Max(4, Height - MainForm.S(2)));
                TextRenderer.DrawText(
                    g, text, Font, textRect, MainForm.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // 右侧分割竖线
                int divX = Width - MainForm.S(25);
                int divPad = MainForm.S(6);
                using (Pen divPen = new Pen(Color.FromArgb(0x28, 0x1F, 0x47), pw))
                {
                    g.DrawLine(divPen, divX, divPad, divX, Height - divPad - MainForm.S(1));
                }

                // 自绘 V 形箭头
                float cx = Width - 12.5f * s;
                float cy = Height * 0.5f;
                Color arrowC = (active || hovered) ? MainForm.AccentCyan : MainForm.TextSecondary;
                using (Pen arrowPen = new Pen(arrowC, Math.Max(1.5f, 1.6f * s)))
                {
                    arrowPen.StartCap = LineCap.Round;
                    arrowPen.EndCap = LineCap.Round;
                    arrowPen.LineJoin = LineJoin.Round;
                    PointF[] chevron = DroppedDown
                        ? new PointF[] { new PointF(cx - 3.6f * s, cy + 1.8f * s), new PointF(cx, cy - 2.0f * s), new PointF(cx + 3.6f * s, cy + 1.8f * s) }
                        : new PointF[] { new PointF(cx - 3.6f * s, cy - 1.8f * s), new PointF(cx, cy + 2.0f * s), new PointF(cx + 3.6f * s, cy - 1.8f * s) };
                    g.DrawLines(arrowPen, chevron);
                }
            }
        }
    }

    // ============================================================
    // 自绘控件 6：深色圆角文本框（冰青聚焦高亮 + 占位提示 + 防子控件二次缩放）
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

        protected override bool ScaleChildren { get { return false; } }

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
            tb.HandleCreated += delegate { ApplyPlaceholder(); LayoutInner(); };
            Controls.Add(tb);
        }

        private void ApplyPlaceholder()
        {
            if (tb.IsHandleCreated && !string.IsNullOrEmpty(placeholder))
            {
                try { SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, placeholder); } catch { }
            }
        }

        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            LayoutInner();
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
            int padX = MainForm.S(10);
            int th = tb.PreferredHeight;
            int y = Math.Max(MainForm.S(2), (Height - th) / 2);
            tb.Location = new Point(padX, y);
            tb.Size = new Size(Math.Max(MainForm.S(20), Width - padX * 2), th);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { tb.Focus(); base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1f);

            if (Width <= 4 || Height <= 4) return;

            RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 6f * s))
            {
                using (SolidBrush fill = new SolidBrush(MainForm.BgInput))
                {
                    g.FillPath(fill, path);
                }

                Color borderC = focused ? MainForm.AccentCyan : (hovered ? MainForm.BorderHover : MainForm.BorderInput);
                using (Pen pen = new Pen(borderC, focused ? MainForm.PenW(1.2f) : pw))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }

    // ============================================================
    // 自绘控件 7：深色圆角数字步进框（全 DPI 自适应 + 防子控件二次缩放）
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

        protected override bool ScaleChildren { get { return false; } }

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
            tb.HandleCreated += delegate { LayoutInner(); };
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

        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            LayoutInner();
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

        private int StepperWidth() { return MainForm.S(24); }

        private void LayoutInner()
        {
            int padX = MainForm.S(10);
            int rightReserve = StepperWidth() + MainForm.S(14);
            int th = tb.PreferredHeight;
            int y = Math.Max(MainForm.S(2), (Height - th) / 2);
            tb.Location = new Point(padX, y);
            tb.Size = new Size(Math.Max(MainForm.S(20), Width - rightReserve), th);
        }

        private Rectangle UpRect()
        {
            int bw = StepperWidth();
            int b = Math.Max(1, MainForm.S(1));
            return new Rectangle(Width - bw - b, b, bw, Math.Max(1, Height / 2 - b));
        }

        private Rectangle DownRect()
        {
            int bw = StepperWidth();
            int b = Math.Max(1, MainForm.S(1));
            return new Rectangle(Width - bw - b, Height / 2, bw, Math.Max(1, Height - Height / 2 - b));
        }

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
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1f);

            if (Width <= 4 || Height <= 4) return;

            RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 6f * s))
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

                int sepX = upR.Left;
                using (Pen sep = new Pen(Color.FromArgb(0x2A, 0x20, 0x4C), pw))
                {
                    g.DrawLine(sep, sepX, 1, sepX, Height - 2);
                    g.DrawLine(sep, sepX, Height / 2, Width - 1, Height / 2);
                }

                // 上下小箭头
                DrawArrow(g, upR, true, (hoverPart == 1 || pressedPart == 1) ? MainForm.AccentCyan : MainForm.TextSecondary, s);
                DrawArrow(g, dnR, false, (hoverPart == 2 || pressedPart == 2) ? MainForm.AccentCyan : MainForm.TextSecondary, s);

                g.Clip = prevClip;

                Color borderC = focused ? MainForm.AccentCyan : (hovered ? MainForm.BorderHover : MainForm.BorderInput);
                using (Pen pen = new Pen(borderC, focused ? MainForm.PenW(1.2f) : pw))
                {
                    g.DrawPath(pen, path);
                }
            }
        }

        private static void DrawArrow(Graphics g, Rectangle r, bool up, Color color, float s)
        {
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f + (up ? 0.5f * s : -0.5f * s);
            float dx = 3.2f * s;
            float dy = 1.9f * s;
            PointF[] pts = up
                ? new PointF[] { new PointF(cx - dx, cy + dy), new PointF(cx, cy - dy), new PointF(cx + dx, cy + dy) }
                : new PointF[] { new PointF(cx - dx, cy - dy), new PointF(cx, cy + dy), new PointF(cx + dx, cy - dy) };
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
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1f);

            if (Width <= 4 || Height <= 4) return;

            RectangleF rect = new RectangleF(pw * 0.5f, pw * 0.5f, Width - pw - 0.5f, Height - pw - 0.5f);
            using (GraphicsPath path = DrawUtil.CreateRoundRect(rect, 7f * s))
            {
                using (SolidBrush bg = new SolidBrush(MainForm.BgLog))
                {
                    g.FillPath(bg, path);
                }
                using (Pen pen = new Pen(MainForm.DividerLine, pw))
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
            float s = MainForm.DpiScale;
            float pw = MainForm.PenW(1f);

            Font kf = KeycapFont ?? Font;
            TextFormatFlags mf = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            Size rightSz = TextRenderer.MeasureText(g, "可立即停止", Font, Size.Empty, mf);
            Size keySz = TextRenderer.MeasureText(g, "F12", kf, Size.Empty, mf);

            int gap = MainForm.S(6);
            int keyW = Math.Max(MainForm.S(36), keySz.Width + MainForm.S(14));
            int keyH = Math.Min(Height - MainForm.S(4), Math.Max(MainForm.S(20), keySz.Height + MainForm.S(4)));

            int rightW = rightSz.Width + MainForm.S(2);
            int rightX = Width - rightW;
            int keyX = rightX - gap - keyW;
            int leftW = Math.Max(MainForm.S(20), keyX - gap);

            TextRenderer.DrawText(
                g, "运行中按", Font, new Rectangle(0, 0, leftW, Height), MainForm.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);

            RectangleF keyRect = new RectangleF(keyX, (Height - keyH) * 0.5f, keyW, keyH);
            using (GraphicsPath kp = DrawUtil.CreateRoundRect(keyRect, 4.5f * s))
            using (SolidBrush kb = new SolidBrush(Color.FromArgb(0x21, 0x17, 0x3D)))
            using (Pen kpen = new Pen(Color.FromArgb(0x76, 0x56, 0xC8), pw))
            {
                g.FillPath(kb, kp);
                g.DrawPath(kpen, kp);
            }
            TextRenderer.DrawText(
                g, "F12", kf, Rectangle.Round(keyRect), MainForm.AccentCyan,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                g, "可立即停止", Font, new Rectangle(rightX, 0, rightW, Height), MainForm.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
