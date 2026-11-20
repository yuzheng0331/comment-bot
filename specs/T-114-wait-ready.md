# T-114 等页面就绪再挂载评论框

## 现象

同一账号、同一视频：

- 脚本：加载后固定等 3 秒 → `[class*='comment-input']` 未找到 → 退出码 3。
- 手工诊断：等 8 秒 → `ci=1`，点它 → `DraftEditor` 出现（`editable=1`）。

差的就是**等待时间**。评论面板是懒挂载的，3 秒不够。

## 改动（`src/send.js`）

把「固定 `setTimeout(3000)` 后再挂载」改成：

1. 先用 `page.waitForSelector` 等**任意一个**挂载候选出现（`[class*='comment-input']`、`[class*='commentInput']`、`[data-e2e='comment-item']`），超时 15 秒。
2. 等到了再走原来的 `mountCommentBox` 顺序点击。
3. 15 秒都没出现 → 打印「页面 15 秒内没出现评论区（可能是账号/视频限制）」，退出码 3。
4. `--wait-sec` 可覆盖 15 秒默认值。

## 验收

1. `node --check src/send.js` 退出码 0。
2. 端口 9333、账号 B 已登录时跑 `--dry-run`（会先探测再退出码 3，但要看到「评论区已就绪」这行日志）。
3. `--probe` 时同样先等就绪再列元素。

## 禁止

- 不加依赖、不碰 `docs/`、不改 `gen*.py`、不改 `platforms.json` 的抖音选择器。
- 不执行 `--send`。

## 回执

`reports/T-114.md`：`node --check` 退出码、dry-run 日志里就绪与否、等待实际耗时。
