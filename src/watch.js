#!/usr/bin/env node
/**
 * 评论数健康检查：定期读取视频的评论总数，判断“我们发的评论到底有没有被别人看见”。
 *
 * 用法：
 *   node src/watch.js --url "https://v.douyin.com/XXXX/" --interval 5 --stall 20
 *
 * 参数：
 *   --port        CDP 端口（默认 9333）
 *   --interval    采样间隔分钟（默认 5）
 *   --stall       连续多少分钟不涨就报警（默认 20）
 *   --once        只采一次就退出
 *
 * 输出：out/health-<视频id>.log，每行 `ISO时间 评论数 增量`
 * 报警时不退出，只在控制台打印【报警】——方便你在发送期间一直挂着。
 */

const fs = require("fs");
const path = require("path");
const { chromium } = require("playwright-core");

const ROOT = path.resolve(__dirname, "..");

function arg(name, def = null) {
  const i = process.argv.indexOf(name);
  if (i === -1) return def;
  const next = process.argv[i + 1];
  return next && !next.startsWith("--") ? next : true;
}

const URL_ = arg("--url");
const PORT = Number(arg("--port", 9333));
const DAILY = !!arg("--daily");
const INTERVAL = DAILY ? 24 * 60 * 60 * 1000 : Number(arg("--interval", 5)) * 60 * 1000;
// 每日模式下采样间隔就是 24 小时，报警阈值给 25 小时（超过一天没涨才提示）
const STALL = DAILY ? 25 * 60 * 60 * 1000 : Number(arg("--stall", 20)) * 60 * 1000;
const ONCE = !!arg("--once");

if (!URL_) {
  console.error("需要 --url <视频地址>");
  process.exit(2);
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function parseCount(text) {
  const t = (text || "").trim();
  if (!t) return null;
  const m = t.match(/^([\d.]+)\s*(万)?$/);
  if (!m) return null;
  const n = Number(m[1]);
  return m[2] ? Math.round(n * 10000) : Math.round(n);
}

async function readCount() {
  const browser = await chromium.connectOverCDP(`http://127.0.0.1:${PORT}`);
  const ctx = browser.contexts()[0];
  const page = await ctx.newPage();
  await page.bringToFront().catch(() => {});
  try {
    await page.setDefaultTimeout(40000);
    await page.goto(URL_, { waitUntil: "domcontentloaded" });
    // 等评论图标出现（它有评论数文本）。用 attached：发送进程会抢前台，页面被节流时
    // 元素可能长时间不可见，但节点已经在 DOM 里，innerText 照样能读。
    await page.waitForSelector("[data-e2e='feed-comment-icon']", { timeout: 40000, state: "attached" });
    await sleep(2000);
    const raw = await page.$eval("[data-e2e='feed-comment-icon']", (el) => (el.innerText || "").trim()).catch(() => "");
    return { url: page.url(), count: parseCount(raw), raw };
  } finally {
    await page.close().catch(() => {});
    await browser.close().catch(() => {});
  }
}

(async () => {
  const first = await readCount();
  if (first.count === null) {
    console.error(`读不到评论数，原始文本=${JSON.stringify(first.raw)}`);
    process.exit(3);
  }
  const videoId = (first.url.match(/\/(?:video|note)\/(\d+)/) || [, "unknown"])[1];
  const logPath = path.join(ROOT, "out", `health-${videoId}.log`);
  fs.mkdirSync(path.dirname(logPath), { recursive: true });

  let last = first.count;
  let lastChange = Date.now();
  const write = (count, delta) => {
    fs.appendFileSync(logPath, `${new Date().toISOString()} ${count} ${delta >= 0 ? "+" : ""}${delta}\n`);
  };
  write(first.count, 0);
  console.log(`[${new Date().toLocaleTimeString()}] 起始 ${first.count}（${videoId}）`);
  if (ONCE) return;

  while (true) {
    await sleep(INTERVAL);
    let now;
    try {
      now = await readCount();
    } catch (e) {
      console.log(`[${new Date().toLocaleTimeString()}] 采样失败：${e.message.split("\n")[0]}`);
      continue;
    }
    if (now.count === null) {
      console.log(`[${new Date().toLocaleTimeString()}] 读到异常文本 ${JSON.stringify(now.raw)}`);
      continue;
    }
    const delta = now.count - last;
    write(now.count, delta);
    if (delta > 0) lastChange = Date.now();
    const stalledFor = Math.round((Date.now() - lastChange) / 60000);
    console.log(`[${new Date().toLocaleTimeString()}] ${now.count}（${delta >= 0 ? "+" : ""}${delta}）停滞 ${stalledFor} 分钟`);
    if (Date.now() - lastChange >= STALL) {
      console.log(`【报警】评论数已 ${stalledFor} 分钟没有增长——当前账号很可能已被隔离，建议停下换号`);
    }
    last = now.count;
  }
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
