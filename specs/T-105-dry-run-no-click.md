# T-105 dry-run 零点击

## 目标

`--dry-run` 不再点任何东西；展开评论面板只在 `--probe` 和 `--send` 里发生。找不到输入框时，dry-run 退出码 3 并说明原因。

## 现状（要改的）

`src/send.js` 目前无条件调用 `openCommentPanel(page)`，连 dry 模式也点，用的是 `div[class*='comment']` + `click({force:true})`——可能命中「关注」等真实控件。

## 验收

1. 改后跑：
   ```
   node src/send.js --url "https://v.douyin.com/kBHKjfQMZWM/" --cdp http://127.0.0.1:9333 --file out\comments-20261120-010408.jsonl --dry-run
   ```
   期望：**退出码 3**，输出里含「评论框需先展开」。用 CDP 的 `Runtime` 前后对比或日志确认：本次运行**没有发生任何 click**。
2. `--probe` 保持可点击，但只允许点评论图标候选（`[data-e2e='feed-comment-icon']`、`[data-e2e='video-comment']`），**删掉 `div[class*='comment']` 这条宽兜底**；点了要打印点了哪个选择器。
3. `--send` 可以调用展开逻辑，同样只允许上述两个图标选择器。
4. `node --check src/send.js` 通过。

## 禁止

- 不得执行 `--send`；不得发布评论。
- 不加依赖、不碰 `docs/`、不改 `gen.py` / `gen-doubao.js`。

## 回执

`reports/T-105.md`：命令、退出码、dry-run 零点击的举证方式、删掉了哪条选择器。
