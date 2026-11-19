# T-107 提交与验证改对

## 背景（实测）

1. **验证是假阳性**：现在用 `document.body.innerText.includes(文本)`，而我们刚把文本打进编辑器，它本来就在 body 里 → 永远"确认成功"。实际没发出去（评论区 `withText=0`）。
2. **发送按钮找不到**：输入文字后，页面可见元素里没有"发送"按钮（只有搜索、开关等），当前选择器 `[class*='commentInput-right-ct'] span[class]:last-of-type` 未命中或命中了别的东西。
3. 抖音网页版评论框是 Draft.js，**Enter 通常直接提交**。

## 改动

`src/send.js`：

1. **提交**：先记 `before = 评论条数`，然后 `page.keyboard.press("Enter")`；等 1.5 秒后若条数没变且编辑器仍有文字，再尝试点按钮选择器（保留原有作为兜底）。
2. **验证**（替换掉 `body.innerText`）：
   - 取 `[data-e2e='comment-item']`，在其中找含该文本的项；
   - **同时**要求 `.public-DraftEditor-content` 的 `innerText` 变空（提交后会清空）；
   - 两者都满足才算成功。
3. 失败时：截图 `out/unconfirmed-*.png`，打印「提交前 N 条 / 提交后 M 条 / 编辑器是否清空」，退出，不重试。

## 验收

1. `node --check src/send.js` 退出码 0。
2. `--dry-run` 仍然零点击、退出码 3。
3. **不要求**跑 `--send`（真发由主控在有人在场时手动执行）。

## 禁止

- 不加依赖、不碰 `docs/`、不改 `gen*.py|js`。
- 不得为了让验证通过而放宽判据（例如又退回 `body.innerText`）。

## 回执

`reports/T-107.md`：`node --check` 与 dry-run 的退出码、新的判据逐条列出来。
