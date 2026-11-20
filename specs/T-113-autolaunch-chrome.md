# T-113 自动拉起带登录态的 Chrome

## 目标

用户不必每次手动起 Chrome。脚本发现调试端口不通时，**自己用同一个 profile 目录拉起浏览器**，等端口就绪后继续。

## 接口

`src/send.js` 新增：

- `--profile <dir>`（默认 `D:\comment-bot\profile`）
- `--port <n>`（默认 9333；`--cdp` 显式给出时以 `--cdp` 为准）
- `--chrome <path>`（默认 `C:\Program Files\Google\Chrome\Application\chrome.exe`）

行为：

1. 先探测 `http://127.0.0.1:<port>/json/version`，通就直接连。
2. 不通 → 用 `--chrome` + `--user-data-dir=<profile>` + `--remote-debugging-port=<port>` + `--no-first-run --no-default-browser-check` 拉起（`spawn`，不等待进程退出）。
3. 每 500ms 探一次端口，最多 20 秒；超时退出码 5，打印「Chrome 没起来，检查 --chrome 路径或 profile 是否被占用」。
4. 起来了打印「已拉起 Chrome（端口 N，profile …）」，继续原流程。

## 验收

1. `node --check src/send.js` 退出码 0。
2. 端口已通时：不重复拉起（日志里没有"已拉起"）。
3. 端口不通时：能拉起并进入原流程（手动结束 Chrome 后跑一次 `--dry-run`，应看到"已拉起 Chrome"，随后按 dry 规则退出码 3）。
4. `--profile` 指向不存在目录时不报错（Chrome 会自己建）。

## 禁止

- 不加依赖（用 `child_process.spawn`）。
- 不碰 `docs/`、不改 `gen*.py`、不改 `platforms.json`。
- 不执行 `--send`。

## 回执

`reports/T-113.md`：三条验证的实际输出、退出码、拉起耗时。
