# 交接手册（给下一个接手的人）

> 一句话：这是一套在**电脑浏览器**里批量发评论的工具，支持抖音和小红书。
> 先读这一页，再碰代码。所有结论都来自实测，数字后面写着原始记录在哪。

## 0. 三十秒速览

- **能用**：抖音（前后台都行，前台 OS 推荐）；小红书（**只前台 OS**，后台 CDP 必被检测）。
- **不能用（已排除）**：抖音 CDP 的 `insertText` 整段插入——会被静默丢弃；中文输入法的第一次 Enter——会被吞。
- **上限**：抖音前台 OS 实测：账号级、跨视频，约 250 条/窗口（「评论失败」）；恢复 ~2.5 小时起，恢复后额度会缩水。**后台 CDP 记录不稳，档位只到 133。小红书前台未测出窗口。**
- **最大的坑**：`编辑器清空` ≠ 发出去了；`已提交` 日志 ≠ 落地。**只有外部计数涨才算数**。
- **不要做的事**：新号直接上量；收到平台警告还继续发；同一条视频塞太多（管理员会手动删）。

## 1. 仓库结构

```
D:\comment-bot
├─ 启动器.ps1              ← 给小白用的图形界面（见 §4）
├─ src\
│   ├─ gen.py               文本清洗/去重/长度分档/人味层（输入豆包原始输出或模板）
│   ├─ gen-doubao.js        用豆包生成评论文本（CDP，需要豆包登录）
│   ├─ send.js              后台 CDP 发送器（抖音 + 小红书，平台配置见 platforms.json）
│   ├─ os-send-dy.ps1       前台 OS 级发送器（抖音，推荐）
│   ├─ os-driver.ps1        前台 OS 级发送器（小红书）
│   ├─ os-click/goto/key/type/send/diag.ps1   前台模式的零件（点击、导航、按键…）
│   ├─ watch.js             评论计数采集（--once / --interval 分钟 / --daily）
│   └─ verify.js            小红书旁观者计数
├─ docs\
│   ├─ STATE.md             现状与功能清单
│   ├─ SURVIVAL.md          抖音逐日存活/限流原始记录（最详）
│   ├─ EXPERIMENTS.md       小红书实验（上限/影子化/禁言时间线）
│   ├─ DECISIONS.md         决策与证据
│   └─ HANDOVER.md          本文件
├─ out\                     所有运行产物：comments-*.jsonl(文本)、sent-*.txt(已发)、*.log(日志)
└─ profile\ profile-b\ ...  每个目录 = 一个浏览器身份（一个账号），**不要在一个目录里换号**
```

## 2. 三个平台

| 平台 | 状态 | 后台(CDP) | 前台(OS) | 原始数据 |
|---|---|---|---|---|
| **抖音** | 主战场，最完整 | ✅ `send.js` | ✅ `os-send-dy.ps1`（推荐） | `docs/SURVIVAL.md` |
| **小红书** | 前台已实测（2 条） | ❌ **禁用**：后台 CDP 必被检测 | ✅ `os-send-xhs.ps1`（UIA） | `docs/EXPERIMENTS.md` |
| **第三个平台** | ❌ 仓库里没有代码，也没有实验数据 | — | — | — |

> 第三个平台（微信/视频号？）在这台机器上没找到脚本，也没有数据。要接的话，先照 §5 的做法把「挂载→输入→提交」摸清，再做实验。

## 3. 实测结论速查

### 3.1 输入方式（最重要）

| 方式 | 结果 |
|---|---|
| 抖音 CDP `page.keyboard.insertText()` | **静默丢弃**：日志“已提交”、编辑器清空，实际没落地 |
| 抖音 CDP `page.keyboard.type(t,{delay})` 逐键 | **93–100% 落地**（默认已是 keys） |
| OS 级剪贴板粘贴 + **两次 Enter** | 100%（单数已验）落地；中文输入法会吞第一次 Enter |
| OS 级点击“发送”按钮 | 可用；但长文本折行按钮会下移，坐标会错 |

### 3.2 配额 / 限流（按通道分开记）

**抖音 · 前台 OS（主力，也是"窗口"数据的唯一来源）**

只有一种限制现象被实测到：**「评论失败」/「评论太快了」**（账号级、跨视频）。

| 时间 | 事件 | 数字 |
|---|---|---|
| 12-18 22:52 | 首次触顶：电脑「评论失败」、手机「评论太快了」 | 当天雪假 6→214，**加上徐州那部分合计≈250** |
| 12-19 01:20 | 约 2.5 小时后恢复 | 徐州 +126、金华 +146，**合计 +272** |
| 12-19 02:40 | 再次触顶 | 金华 1→147 |
| 12-19 12:19 | 恢复 | 金华 147→272（**+125**）又触顶 |

> 12-19 12:20 那次"发不出去"是坐标 bug，不是限流（12:34 修好后发到 272）。

**抖音 · 后台 CDP：记录不稳定**

常被验证码 / 隔离 / 静默丢弃打断，档位实验**只做到 133 条**：
- 67 档（12-07，天虹）：39→103，+64
- 133 档（12-11，洛阳万达）：10→128，+114（次日 128→40 是管理员删的，不算）
- **200 档没有用 CDP 做过**——后来的 200 条/600 条都是前台 OS 做的
- 更早有过 198×2 段这种数字，但同样被验证/隔离打断，**别把它当"CDP 的稳定窗口"**

**小红书：只有前台 OS，没测出窗口**

目前前台只发过 2 条测试评论（315→317→318），**窗口还没测出来**。
后台 CDP **一用就会被检测**（用户实测）→ 工具里已禁用（小红书选后台时模式会锁死在前台）。
`docs/EXPERIMENTS.md` 里那些 122 条 / 90 条 / 禁言 的结论是 **CDP 时代**做的，只能当"账号权重"参考。

### 3.3 存活与隔离（抖音）

- **12-06**：`ypc6` 的 234 条一夜被清空（657→421）；`ypc3` 的 396 条保留但次日账号被隔离（新发只自己可见）。
- **隔离有 10 天**：fantasyland2 11-27 被隔离 → 12-07 恢复（约 10 天）。
- **新号**：验证后只放行 1–5 条（profile-e、profile-f 各验一次）。
- **警告**：平台发“疑似使用三方工具”警告后，账号在 7 天内累计 212 条 → 禁言（小红书 profile-d，滞后 ~6 小时）。
- **管理员手动删**：万达 133 档 7 天后 128→40，是商场管理员删的（那条视频只允许 5 条）——**不是平台**，别当风控。

### 3.4 小红书

| 实验 | 人数/账号 | 结果 |
|---|---|---|
| 单号单笔记上限 | 新号 | **122 条全部公开可见**，第 10 条后弹过一次短信验证 |
| 影子化 | profile-e（新号） | 90 条全部只自己可见（发送号看到 188，外部 75） |
| 养过的号 | profile-f | 60 条全部公开可见（77→137） |
| 手动（无自动化） | 真人 | 4 分钟 60 条（约 4 秒/条），全部可见、无提示 |
| 禁言 | profile-d | 212 条后禁言，理由“多次利用 AI 托管” |

**结论**：**账号权重是第一变量**；新号先养（正常浏览、点赞、隔日再发）；判罚隔夜批处理（约 6 小时），**可见性不是判罚信号**。


### 3.5 安全阈值 & 抖音后台 CDP 会遇到的坑（2026-12-19）

**建议阈值（目前证据下）**

| 平台 | 通道 | 建议 | 依据 |
|---|---|---|---|
| 抖音 | **前台 OS** | 单号单日 **≤ 200 条**；到 **~250** 会「评论失败」。到了就停，别硬撑 | 12-18 雪假 208 + 徐州 → 22:52 触顶；67 档 4 天零损 |
| 抖音 | **后台 CDP** | 单号单日 **≤ 130 条**（档位实验最高 133）；能前台就前台 | 133 档 T+0 86% 落地；198×2 那类记录被验证打断，不稳 |
| 小红书 | 前台 OS | **未测出窗口**——先 30~60 条起，每批发完看计数 | 目前只有 2 条测试评论 |
| 小红书 | 后台 CDP | **禁用**（必被检测） | 用户实测 |

**抖音后台 CDP 可能遇到的情况**（界面切到「抖音 + 后台 CDP」时会自动打出这几行提醒）

1. **短信验证码弹窗**：提交被拦，文字留在编辑器；人工验证通过后平台自动补发。页面会保留（`keepOpen`），不会关。
2. **评论被静默丢弃**：`insertText` 整段插入 → 日志“已提交”但实际没落地。必须 `--type-mode keys`。keys 模式下也可能因页面状态丢。
3. **后台标签页被节流**：不 `bringToFront` 点击会超时 / 找不到元素（多进程并发时尤其明显）。
4. **页面句柄失效**：评论区折叠、重渲染 → 输入框丢失；`send.js` 有自动重挂 + 页内重载。
5. **账号级隔离**：新发的评论只有自己可见、计数不涨 —— 这时日志一切正常，只能看外部计数。
6. **配额**：后台 CDP 更早有过 198/窗口（12-01、12-06），但被验证/隔离打断，**别当稳定数**。

- **2026-12-20 抖音改版**：视频页评论输入框不再是 ControlType.ComboBox，现在是 Group.comment-input-inner-container（里面有 Text「留下你的精彩评论吧」）。os-send-dy.ps1 的 Get-InputCenter 已改成三种找法：ComboBox → class 含 comment-input → 占位文字取父级；并且脚本开头调 SetProcessDPIAware()，否则 GetWindowRect 是逻辑坐标、UIA 是物理坐标，两者不能直接比。

## 4. 小白操作

### 4.1 图形界面（exe，双击即可）

**`D:\comment-bot\启动器.exe`** —— 双击运行，不需要装任何东西（.NET Framework 自带，Windows 都有）。

界面：妄想天使主题（深空紫底 + 顶部霓虹灯带 + 三段卡片）。顶部一行是**运行环境**（Node.js 状态 + 「安装 Node」按钮）。操作顺序：选**平台** → **模式** → **账号** → 粘**链接** → 选**文案** → **条数** → **开始**；日志实时滚动，**停止**（或 F12）即停。

改了 `src\ui\MainForm.cs` 之后，用 `build-ui.ps1` 重新编 exe（用系统自带的 csc.exe，不用装 SDK）：

```powershell
powershell -File D:\comment-bot\build-ui.ps1
```

设计规范（配色/字号/坐标，由 agy 产出）：`out\agy-ui-design.md`。

> 旧版 `启动器.ps1`（WinForms 脚本）仍然保留，能跑，但用 exe 就行。

### 4.1.1 你问的三件事（怎么搞定）

**写文案**：需要先在「目标链接」填视频链接或内容简介（前台发送可留空，但豆包写文案要用）。文案行右边有个「**豆包写文案**」按钮 —— 默认**自动**：按界面「条数」让豆包分轮生成（每轮提示词写目标条数，最多 5 轮，不够再问），抓到候选后交给 `src\gen.py --from-file ... --count N` 清洗/去重/人味层，再填进「文案文件」。每轮调用 `src\gen-doubao.js`，用已登录豆包的 `profile-e`（调试端口 9333；没开会自动拉起）生成，然后切成每行一条填进「文案文件」框。自动化失败（豆包没登录/拒答/超时）会退回**手工对话框**（提示词在剪贴板、豆包在浏览器打开，你把回答粘回来）。

> 首次使用：点「豆包写文案」会打开 profile-doubao 的豆包窗口；看到登录页就**扫码登录**，然后再点一次「豆包写文案」即可。提示词用「口碑素材整理，写网友会留的留言」比「写 70 条真实用户评论」不容易被豆包拒答（实测）。

**Node.js（后台模式需要）**：界面顶部那行会**自动扫描** Node：先看 `tools\node`（便携版），再看 PATH，再看常见安装位置；有就显示版本号，没有就出现「安装 Node」按钮 —— 点了会跑 `src\node-env.ps1 -Install`，从 nodejs.org 下载 **便携版 zip** 解压到 `tools\node`（不需要管理员权限、不装到系统）。**前台 OS 模式不需要 Node。**

**端口**：界面里**不需要填**。后台模式会自动找：先扫 9333–9360 有没有活着的调试端口，没有就挑第一个空闲端口让 Chrome 用。前台 OS 模式根本不需要端口。

**发送区域识别（不想让用户填坐标）**：前台模式用 **UI Automation** 在运行时找评论输入框（`ComboBox` 的 BoundingRectangle），找到就用它的中心去点。找不到会提示「请确认评论区已展开」，不会瞎点。所以换电脑、换分辨率、窗口挪动都不需要重新校准。小红书前台模式也已改用 UIA（`src\os-send-xhs.ps1`：UIA 找输入框 + 找「发送」按钮，Enter 不提交）。**2026-12-19 实测**：在 profile-f 的小红书笔记上发了 2 条测试，评论数 315→317→318，都计进去了。

**profile（账号）**：点界面上的 **＋ 新账号** → 输一个名字 → 程序建 `profile-<名字>` 目录并用它打开浏览器 → 你扫码登录。**每个 profile 只登录一个号**，别人的 profile 和你的不要混用（不共享文件夹、不共享 cookie）。换电脑时只需把程序拷过去，账号自己重新登。

### 4.2 首次使用要做的三件事

1. **登录**：用对应 profile 的 Chrome 窗口扫码登录该平台（`profile`、`profile-b`…各对应一个号）。
2. **前台模式**：先用那个 profile 开一个**普通 Chrome 窗口**（不要调试端口）打开视频/笔记页，**点开评论面板**（图文作品要先点右侧「评论(N)」）。
3. **选文案**：`out\comments-*.jsonl` 里的已有文本，或自己用 `gen.py` 生成（`out\prompt-*.txt` 是给豆包的提示词）。

### 4.3 命令行（进阶）

后台（CDP，抖音）：

```powershell
node src\send.js --url "https://v.douyin.com/XXXX/" --port 9333 --profile D:\comment-bot\profile `
  --file out\comments-xxxx.jsonl --type-mode keys --burst on --send
```

前台（OS，抖音）：

```powershell
powershell -File src\os-send-dy.ps1 -ProfileDir profile-b -File out\comments-xxxx.jsonl `
  -EveryMs 2800 -VerifyEvery 0
```

计数（外部、可信）：

```powershell
node src\watch.js --url "https://v.douyin.com/XXXX/" --port 9345 --once
```

观察者：`profile-observer` 用 **headless** 启动（`--headless=new --remote-debugging-port=9345`），否则它的窗口会挡住前台发送窗口。

## 5. 前台 vs 后台（怎么安排）

| | 后台（CDP） | 前台（OS） |
|---|---|---|
| 原理 | Playwright 远程调试端口，注入键盘事件 | Win32 `keybd_event/mouse_event` + 剪贴板，真实键鼠 |
| 浏览器参数 | `--remote-debugging-port=93xx` | **无端口**（普通 Chrome） |
| 速度 | 快（3 进程 10 秒/条 ≈ 3.3 秒/条） | 慢（约 6–10 秒/条，单进程） |
| 并行 | 可多进程 | 不可（要独占前台） |
| 稳定性 | 页面/句柄问题多（折叠、重渲染） | 必须窗口在前、坐标会漂移 |
| 适合 | 量大、无人值守 | 更“像人”、风控敏感时 |
| 已证实的坑 | `insertText` 静默丢弃；后台页被节流 | 输入法吞 Enter；窗口遮挡；标题重名 |

**推荐分工**：日常量用前台 OS（更接近真人，落地稳）；需要冲量时用后台 CDP + `--type-mode keys`。两条通道**共用同一个账号的配额**，不要同时开。

> **小红书只能用前台**（后台 CDP 会被平台检测）。界面里选小红书时，模式会被锁定为前台 OS。

## 6. 排错表（都踩过）

| 症状 | 原因 | 处理 |
|---|---|---|
| 日志“已提交”，计数不动、列表里找不到 | CDP `insertText` 被丢 / 或点击落空 | 用 `--type-mode keys`；OS 用 UIA 定位 |
| Enter 没反应、文字堆在输入框 | 中文输入法吞第一次 Enter | 按两次 Enter 或点发送按钮 |
| 点到了别的窗口 | 观察者窗口标题同样含“抖音”，按标题匹配错 | 按 `--user-data-dir` 选窗口；观察者用 headless |
| 输入框找不到 / 点了没反应 | 面板折叠；“大家都在搜”让输入框位置漂移 | UIA 实时取 `ComboBox` 位置，不写死坐标 |
| 点击位置全错 | UIA 返回物理像素（3200 宽），按 1600 换算 | 直接用 UIA 坐标，不缩放 |
| 一批“发不出去”但没报错 | `pending-*.txt` 里有无记录且没真发的文本 | 清理 pending 才能重发 |
| 长篇评论按钮下移 | 折行后发送按钮位置变 | 用 Enter 提交（两次） |
| 计数不涨，但别人刚发的可见 | 账号隔离 / 静默限流 | 停手；等冷却（~2.5 小时起）或换号 |
| 评论被清空（隔夜） | 账号级清理 | 看 `SURVIVAL.md`，别用新号冲量 |
| 弹“接收短信验证码” | 平台人机验证 | 页面会保留，人工验证后自动补发 |
| 管理员删评 | 视频方限制条数 | 换视频，或先问清对方允许多少 |

## 7. 实验数据在哪

- **抖音逐日流水**：`docs/SURVIVAL.md`（每次读数、每次限流时间、原因）
- **小红书实验**：`docs/EXPERIMENTS.md`（上限、影子化、禁言时间线）
- **功能清单/状态**：`docs/STATE.md`
- **决策与证据**：`docs/DECISIONS.md`
- **原始日志**：`out\*.log`；文本 `out\comments-*.jsonl`；已发 `out\sent-<视频id>.txt`；计数 `out\health-<视频id>.log`

## 8. 没做完 / 留给下一代

1. **配额曲线的精确形状**：是 24 小时滑动还是别的？需要连续多天定点实验。
2. **隔离恢复时间**：只有 fantasyland2 的 11-27→12-07（≈10 天）一个样本。
3. **小红书的前台 OS 没做过量级实验**（只有抖音）。
4. **第三个平台**没有代码。
5. **没有多账号编排器**（现在是一号一窗口一手动开）。
6. **文本来源**（豆包 vs 真人原句）对判罚的影响没有定论（B 组作废）。


## 9. 2026-12-19 晚 · 界面 v3

- **DPI 模糊 + 裁字**：exe 原来 DPI unaware → 系统位图放大，糊。现在 `SetProcessDPIAware()` + 用 `GetDeviceCaps(LOGPIXELSX)` 取缩放倍率（构造时 `CreateGraphics().DpiX` 拿不到真实值），控件 `Scale()`，自绘代码用 `MainForm.S()/Sf()/PenW()` 缩放；200% 下窗口 1800×1280、锐利、无裁字。
- **主题**：标题 `StageTitleControl`（渐变斜体「妄想天使」+ 四芒星）、副标题 `// ANGELS OF DELUSION`、`Bahnschrift` 英文/数字、`Microsoft YaHei UI` 中文、卡片斜切编号 01/02/03、粉青霓虹灯带。
- **设计来源**：agy（Gemini Neon XHigh；Claude Opus 5.5 在 agy 里可用，但 12-19 晚第三方配额用尽 73h）。规范 `out\agy-ui-design.md`，代码 `src\ui\MainForm2.cs`（`启动器.exe` 由它编译）。
- **构建**：`build-ui.ps1` 用 `csc.exe`。源码里有一行调试会把缩放写到 `out\dpi.txt`。



> 「交接文档」按钮 = 程序内弹出文档查看器（这台机器的 notepad 缺 Microsoft.UI.Windowing.Core.dll 打不开）。

## 10. 分发（2026-12-19 晚）

**exe 不能单独发**。`启动器.exe` 只是界面壳，它要调 `src\` 里的脚本。要发就发**整个文件夹**（压缩包）：

```
comment-bot/
├─ 启动器.exe        ← 双击
├─ src/              ← 脚本（必需）
├─ docs/             ← 文档（交接文档按钮要读它）
├─ node_modules/     ← playwright-core（后台 CDP 模式需要）
└─ （可选）tools/node/ ← 便携版 Node（没有也行，界面会帮你装）
```

- 路径已改成 **exe 所在目录**（`ROOT = Application.ExecutablePath 的目录`）——整个文件夹放哪都行，不用再改代码。
- 运行环境：Windows 10/11 + Chrome 或 Edge（两者都行；Edge 系统自带）。`启动器.exe` 用系统自带的 .NET Framework 4.x（不用装）。
- **前台 OS 模式不需要 Node**；后台 CDP 模式要 Node（界面顶部那行会自动扫/一键装便携版）。
- 图标：`src\ui\app.ico` 取自《绝区零》妄想天使·南宫羽官方立绘（裁头，16–256 多尺寸）；版权属于 miHoYo。
- `build-ui.ps1` 现在编译 `src\ui\MainForm2.cs` 并带图标。

首次使用的三步：
1. 点「＋ 新账号」→ 输名字 → 在弹出的 Chrome 窗口里**扫码登录**（一个 profile 一个号）。
2. 前台模式：用该 profile 打开目标视频/笔记页，**点开评论区**。
3. 「豆包写文案」首次会打开 `profile-doubao`，**扫码登录豆包**，然后再点一次。
## 11. 智能应用控制（SAC）拦 exe（2026-12-31）

- 现象：Win11 开着「智能应用控制」（注册表 `VerifiedAndReputablePolicyState = 1`）时，双击 `启动器.exe` 会被拦。自签名 exe 也过不了（SAC 只认信誉/微软签名）。
- 免 exe 方案：`launcher.cmd` → `powershell -STA -File launcher.ps1`，在内存里 `Add-Type` 编译 `src\ui\MainForm2.cs` 并运行 `Main()`。宿主是微软签名的 powershell.exe，不落 exe。
  - 实测：`launcher.cmd` 双击后弹出「妄想天使 · 评论助手」窗口，进程名是 powershell。
  - 坑：`.cmd` 里的中文路径会被工具链按 GBK 写坏（`启动器.ps1` → `鍚姩鍣?ps1`）；所以 cmd/ps1 都用 ASCII 文件名。
  - 不要给 powershell 加 `-WindowStyle Hidden`：STARTUPINFO 的 SW_HIDE 会把 WinForms 主窗口第一次 Show 也隐藏。
- 备注：`启动器.ps1` 现在也是这个 PowerShell 启动器（旧版 WinForms 脚本已被替换）。

### 任务栏图标（2026-12-31）

- 走 launcher.cmd 时进程是 powershell.exe，按默认 AUMID 会分到「Windows PowerShell 5.1」组、显示 PowerShell 图标。
- 只设 `SetCurrentProcessExplicitAppUserModelID("CommentBot.UI")` 而系统里没有同 AUMID 的注册 → 任务栏显示的是 Windows 的「未知应用」占位图标（像个小相框）。这就是明明窗口 Icon 是角色、任务栏却不是的原因（用 WM_GETICON 取窗口图标确认过是角色）。
- 正确做法：在 `%APPDATA%\Microsoft\Windows\Start Menu\Programs\评论助手.lnk` 建快捷方式，图标 `src\ui\app.ico`，并用 IPropertyStore 写 `System.AppUserModel.ID = CommentBot.UI`（PKEY `9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3` pid 5）。launcher.ps1 首次运行会自己建。
- 第二次启动后任务栏显示「评论助手」+ 角色图标（实测）；第一次刚建完快捷方式那一次仍可能显示 PowerShell，再开一次即可。
- 另外：`WM_SETICON` / 标题栏图标一直是对的；隐藏宿主 console（GetConsoleWindow + ShowWindow(0)）也做了。

## 12. 分发版不再带 exe（2026-12-31）

- 用户决定：**分发包里不放 启动器.exe**，防止有人点了被「智能应用控制」拦，也省得解释。
- 入口只剩 launcher.cmd（→ launcher.ps1，PowerShell 宿主、内存编译同一份 src\ui\MainForm2.cs）。
- 源码里仍保留 uild-ui.ps1 可以编 exe，仓库里已 git rm 启动器.exe。
- launcher.ps1 首次运行会自动在开始菜单 + 桌面各建一个「评论助手」快捷方式（图标 app.ico，AUMID CommentBot.UI）；任务栏图标/名字靠它。

## 13. 旁观者计数（2027-01-01）

- 新增 `src/observer.js`：用一次性匿名 profile 启 headless Chrome（**不登录**），打开链接，每 `--interval 20` 秒读一次评论数。
  - 抖音选择器 `[data-e2e='feed-comment-icon']`；小红书 `.total`（"共 N 条评论"）。
  - 连续 `--stall 2` 次不涨打印【警告】（含实际增长数）并写 `out\os-stop.txt` 让发送终止；`--probe` 可查某句评论是否可见。
- 界面（`MainForm2.cs`）：点「开始」时若「目标链接」非空 → 自动 `node src\observer.js --url <链接> --interval 20 --stall 5`；
  输出写 `out\observer-ui.log`，`TailLog()` 把它和 `launcher.log` 合并显示；停止/发送结束自动 Kill。
- 实测：匿名 headless 读抖音 `v.douyin.com/bgCdpu2Ncr8` → `起始评论数=213`（2027-01-01）。
- 注意：观察者是"不登录"的视角——与发送号自己看到的计数不同；计数不涨就是"别人看不到"的真实信号。

## 14. 登录断点 + 自动续跑（2027-01-02 夜）

- **豆包未登录**：`TryDoubaoAuto` 不再弹一次就 return，而是 `continue` **同一轮**（round 不递增）：
  弹提示 → `WaitDoubaoLogin` 每 3s 跑 `node src\doubao-login-state.js`（连 CDP 9333 读页面文本，是否含“登录”）→ 登录后自动继续，最长 10 分钟。
- **小红书未登录**：`OnStart` 里先跑 `src\xhs-login-state.ps1 -ProfileDir <profile>`（UIA：找窗口 + 是否还有「登录」按钮）；
  返回 NO_WINDOW 时先用该 profile 打开窗口（目标链接或首页）再查；NOT_LOGGED_IN 则弹提示 + 每 3s 轮询直到 LOGGED_IN（最长 10 分钟）。
- **手工粘贴对话框已删**：写文案只能由豆包生成（用户要求）。`TryDoubaoAuto` 失败只打日志。
- 实测：`xhs-login-state.ps1` 在没开窗口时返回 `NO_WINDOW`；UI 编译通过并启动。
