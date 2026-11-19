# 现状

## 现在到哪了（2026-11-20）

- 项目已建：`CLAUDE.md`（边界 + 工作流 + 证据规则）、`docs/`、`specs/`、`reports/`、`scripts/docs_sync.py`、`.githooks/pre-commit`（已启用，实测通过）。
- **`src/gen.py` 可用**：两种后端，`--llm`（OpenAI 兼容）或模板；字符 3-gram 去重；输出 `out/comments-<时间>.jsonl`；同 seed 同结果（实测 30/30，丢弃 20）。
- **`src/send.js` 可用（未在真实页面验证）**：连 `127.0.0.1:9222` 的 Chrome，`--probe` 列出可输入元素，`--dry-run` 只打印计划，`--send` 真发；指数间隔 + 5% 长停；**发完等页面出现该文字才算成功**，否则截图并停下。
- **抖音评论区已校准**（2026-11-20，Chrome 157 / CDP 9333）：评论框是 Draft.js，选择器 `.public-DraftEditor-content`；首屏没有评论框，必须先点开面板（`openCommentPanel` 依次试 `feed-comment-icon` → `video-comment` → `div[class*='comment']`，`force:true` 或 `dispatchEvent` 兜底）。**`--dry-run` 已改为零点击**（T-105）：首屏找不到评论框时退出码 3 并提示先跑 `--probe`；展开面板只在 probe/send 里发生，且只点 `feed-comment-icon`/`video-comment`，宽兜底 `div[class*='comment']` 已删。举证方式：probe 会打「点了评论图标」日志，dry-run 全程无该日志。**评论框挂载入口已定**（T-106）：点 `[class*='comment-input']` 后 1.5 秒内挂载 Draft.js 编辑器（实测第 1 步即命中，宽 509px）；点评论图标无效，面板本来就在。**已真发 2 次**：评论确实发出（用户在手机端看到），但**网页版评论区不显示自己刚发的评论**（整页文本、滚动后 15 条都没有）→ 判据收敛为「编辑器清空 + 条数未减少」，结果记为 `submitted`，不再写「已确认」（T-108）。旧判据 `body.innerText` 是假阳性，查评论列表是假阴性，两者都弃用。
- **豆包抓取已跑通**（T-103）：登录态正常，一次抓到 30 行，选择器 `[class*='receiveMessage'] [class*='container-']`（取最后一个匹配）。链路现在是：`gen-doubao.js` 抓 → `gen.py --from-file` 清洗去重 → `send.js` 发布。
- **长度混杂已实现但效果受限**（T-109）：`--mix 3:5:2` 按短/中/长分档取样，同 seed 可复现、总数准确；但模板词库与豆包文案本身偏中等长度，实测落到 `短2/中28/长0`。已把长度要求写进 `out/prompt.txt`（豆包侧按 10/15/5 生成），取样端才有料可分。
- 未做：多账号、DOM 快照 diff。

## 未决

- 目标平台先定哪个：抖音网页版 / 小红书网页版，两者的输入框与按钮结构不同。
- 生成后端已定：**豆包为主、模板兜底**。对照实测 30 条 vs 30 条，见 `docs/DECISIONS.md`；`gen.py` 支持 `--from-file`（接豆包输出）、`--llm`（免费 API）、模板三种来源。
- 仍需一次 probe：豆包网页版/客户端的输入框与“生成结束”判据，才能把豆包这一步自动化。
