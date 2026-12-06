#!/usr/bin/env node
/**
 * 单笔记单号上限实验：一批批地发，每批发完用**匿名旁观者**读一次评论数。
 * 旁观计数不再增长 → 判定这一轮进入“仅自己可见”，立即停。
 *
 * 用法：
 *   node src/exp.js --url "https://xhslink.cn/o/XXXX" --file out/batch.jsonl \
 *       --cdp http://127.0.0.1:9335 --batch 20 --median 20 [--max 200]
 *
 * 输出：控制台逐步打印，结果写 out/exp-<笔记id>.log
 */

const fs = require("fs");
const path = require("path");
const { execFileSync } = require("child_process");

const ROOT = path.resolve(__dirname, "..");

function arg(name, def = null) {
  const i = process.argv.indexOf(name);
  if (i === -1) return def;
  const next = process.argv[i + 1];
  return next && !next.startsWith("--") ? next : true;
}

const URL_ = arg("--url");
const FILE = arg("--file");
const CDP = arg("--cdp", "http://127.0.0.1:9335");
const BATCH = Number(arg("--batch", 20));
const GAP_MIN = Number(arg("--gap-min", 8));
const GAP_MAX = Number(arg("--gap-max", 20));
const IDLE_MIN = Number(arg("--idle-min", 60));
const IDLE_MAX = Number(arg("--idle-max", 180));
const MAX = Number(arg("--max", 200));

if (!URL_ || !FILE) {
  console.error("需要 --url 和 --file");
  process.exit(2);
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function observerCount() {
  const out = execFileSync(process.execPath, [path.join(__dirname, "verify.js"), "--url", URL_], {
    cwd: ROOT,
    encoding: "utf8",
  });
  const m = out.match(/count=(\d+)/);
  return m ? Number(m[1]) : null;
}

function sendBatch() {
  const out = execFileSync(
    process.execPath,
    [
      path.join(__dirname, "send.js"),
      "--platform", "xhs",
      "--cdp", CDP,
      "--url", URL_,
      "--file", FILE,
      "--limit", String(BATCH),
      "--burst", "on",
      "--gap-min", String(GAP_MIN),
      "--gap-max", String(GAP_MAX),
      "--idle-min", String(IDLE_MIN),
      "--idle-max", String(IDLE_MAX),
      "--send",
    ],
    { cwd: ROOT, encoding: "utf8" }
  );
  const submitted = (out.match(/已提交/g) || []).length;
  return { submitted, out };
}

(async () => {
  const id = (URL_.match(/\/o\/(\w+)/) || [, "unknown"])[1];
  const logPath = path.join(ROOT, "out", `exp-${id}.log`);
  fs.mkdirSync(path.dirname(logPath), { recursive: true });
  const log = (s) => {
    const line = `${new Date().toISOString()} ${s}`;
    console.log(line);
    fs.appendFileSync(logPath, line + "\n");
  };

  let baseline = observerCount();
  if (baseline === null) {
    console.error("旁观者读不到评论数，先手动确认链接可匿名访问");
    process.exit(3);
  }
  log(`baseline(observer)=${baseline}`);

  let sent = 0;
  let stall = 0;
  for (let round = 1; sent < MAX; round++) {
    const before = observerCount();
    const r = sendBatch();
    sent += r.submitted;
    await sleep(60000); // 等计数刷新
    const after = observerCount();
    const delta = after === null ? null : after - before;
    log(`round=${round} submitted=${r.submitted} total_sent=${sent} observer ${before}->${after} delta=${delta}`);

    if (delta === null || delta <= 0) {
      stall++;
      log(`STALL ${stall}: 旁观计数没涨，本批大概率只自己可见`);
      if (stall >= 2) {
        log(`STOP: 连续两批不可见，判定该号在该笔记的可见上限约 ${sent - r.submitted} 条`);
        break;
      }
    } else {
      stall = 0;
    }
  }
  log(`final observer=${observerCount()} sent=${sent}`);
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
