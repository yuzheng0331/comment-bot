# T-106 评论框挂载方式改对

## 目标

抖音评论框的挂载入口不是评论图标。实测：点 `[class*='comment-input']` 后，`public-DraftEditor-content` 立刻出现（宽 509px）；点 `[data-e2e='feed-comment-icon']` 无效（面板本来就开着）。

## 改动

`src/send.js` 的 `openCommentPanel`（或改名 `mountCommentBox`）按顺序尝试，**普通 click，不加 force**：

1. `[class*='comment-input']`
2. `[class*='commentInput']`
3. `[class*='DraftEditor']`
4. 兜底才用 `[data-e2e='feed-comment-icon']` / `[data-e2e='video-comment']`（`force:true` 或 `dispatchEvent`）

每次点击打印「挂了哪一步、点了哪个选择器」。点完等 1.5 秒再检测 `[contenteditable='true']`。

## 验收

1. `node src/send.js --probe --url "https://v.douyin.com/kBHKjfQMZWM/" --cdp http://127.0.0.1:9333` → 退出码 0，输出里 `editable` **非空**，且日志说明点了第几步。
2. `--dry-run` 仍然**零点击**：退出码 3，输出含「评论框需先展开（--dry-run 不点击，请先跑 --probe）」。
3. `node --check src/send.js` 通过。

## 禁止

- 不执行 `--send`；不发布评论；不点任何「关注/点赞/收藏/分享」控件。
- 不加依赖、不碰 `docs/`、不改 `gen*.py|js`。

## 回执

`reports/T-106.md`：两条命令退出码、`editable` 内容、点了第几步。
