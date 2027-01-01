#!/usr/bin/env node
/**
 * 旁观者观察：不登录（匿名 profile），定期读视频/笔记的评论总数，判断"我们发的评论有没有被别人看见"。
 *
 * 用法：
 *   node src/observer.js --url "https://v.douyin.com/XXXX/" --interval 20 --stall 5
 *   node src/observer.js --url "..." --once
 *
 * 参数：
 *   --url        目标视频/笔记地址（必填）
 *   --interval   采样间隔（秒，默认 20）
 *   --stall      连续多少次不涨就报警并停止发送（默认 2）
 *   --once       只采一次就退出
 *   --profile    指定 profile 目录（默认用一次性临时目录，完全匿名、不碰发送号的登录态）
 *   --probe      额外查找一句评论文字是否可见（可重复）
 * 输出：stdout 每行 `[观察者] HH:MM:SS 评论数=N 变化=+x`
 */

const fs = require("fs");
const os = require("os");
const path = require("path");
const { chromium } = require("playwright-core");

const ROOT = path.resolve(__dirname, "..");

const CHROME = (() => {
  const p = [
    "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
    "C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe",
    "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe",
    "C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe",
  ];
  for (const c of p) { try { if (fs.existsSync(c)) return c; } catch (_) {} }
  return p[0];
})();

function arg(name, def = null) {
  const i = process.argv.indexOf(name);
  if (i === -1) return def;
  const next = process.argv[i + 1];
  return next && !next.startsWith("--") ? next : true;
}
function argAll(name) {
  const out = [];
  process.argv.forEach((a, i) => {
    if (a === name && process.argv[i + 1] && !process.argv[i + 1].startsWith("--")) out.push(process.argv[i + 1]);
  });
  return out;
}

const URL_ = arg("--url");
const URL_MATCH = String(URL_ || "").match(/https?:\/\/\S+/);
const TARGET = URL_MATCH ? URL_MATCH[0] : URL_;
const INTERVAL = Number(arg("--interval", 20)) * 1000;
const STALL = Number(arg("--stall", 2));
const ONCE = !!arg("--once");
const PROFILE = arg("--profile");
const PROBES = argAll("--probe");

if (!URL_) { console.error("需要 --url"); process.exit(2); }

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const ts = () => new Date().toTimeString().slice(0, 8);

function parseCount(raw) {
  const t = String(raw || "").replace(/\s/g, "");
  let m = t.match(/^([\d.]+)(万)?$/);
  if (m) return Math.round(Number(m[1]) * (m[2] ? 10000 : 1));
  m = t.match(/([\d.]+)(万)?/);
  if (m) return Math.round(Number(m[1]) * (m[2] ? 10000 : 1));
  return null;
}

async function readOnce(page) {
  // 平台二选一：抖音评论图标 / 小红书 .total
  return await page.evaluate(() => {
    const dy = document.querySelector("[data-e2e='feed-comment-icon']");
    if (dy) return { raw: (dy.innerText || "").trim(), src: "douyin" };
    const x = document.querySelector(".total");
    if (x) return { raw: (x.innerText || "").trim(), src: "xhs" };
    return { raw: null, src: null };
  });
}

(async () => {
  const tempProfile = PROFILE ? null : fs.mkdtempSync(path.join(os.tmpdir(), "comment-observer-"));
  const profileDir = PROFILE || tempProfile;
  const ctx = await chromium.launchPersistentContext(profileDir, {
    executablePath: CHROME,
    headless: true,
    viewport: { width: 1280, height: 900 },
  });
  const page = ctx.pages()[0] || (await ctx.newPage());
  try {
    await page.goto(TARGET, { waitUntil: "domcontentloaded", timeout: 45000 });
    await sleep(6000);
    await page.keyboard.press("Escape").catch(() => {});
    await sleep(500);

    let last = null;
    let first = null;
    let stall = 0;
    for (;;) {
      let info;
      try {
        info = await readOnce(page);
      } catch (e) {
        console.log(`[观察者] ${ts()} 读取失败：${String(e.message).split("\n")[0]}`);
        info = { raw: null, src: null };
      }
      const n = parseCount(info.raw);
      if (n === null) {
        console.log(`[观察者] ${ts()} 读不到评论数（raw=${JSON.stringify(info.raw)}）`);
        if (ONCE) break;
        await sleep(INTERVAL);
        continue;
      }
      if (last === null) {
        console.log(`[观察者] ${ts()} 起始评论数=${n}`);
        first = n;
      } else {
        const d = n - last;
        if (d > 0) {
          stall = 0;
          console.log(`[观察者] ${ts()} 评论数=${n} 变化=+${d}`);
        } else {
          stall++;
          console.log(`[观察者] ${ts()} 评论数=${n} 变化=${d}（连续 ${stall} 次没涨）`);
          if (stall >= STALL) {
            const total = n - first;
            console.log(`[观察者] ${ts()} 【警告】评论数连续 ${stall} 次没有增加（约 ${stall * Math.round(INTERVAL/1000)} 秒）；起始 ${first} → 现在 ${n}，实际增长=${total >= 0 ? "+" + total : String(total)}——可能账号被隔离/限流，或别人看不到刚发的评论。已写停止文件，发送将终止`);
            try {
              const sf = path.join(ROOT, "out", "os-stop.txt");
              fs.mkdirSync(path.dirname(sf), { recursive: true });
              fs.writeFileSync(sf, "observer-stall");
            } catch (e) {
              console.log(`[观察者] 写停止文件失败：${e.message}`);
            }
            break;
          }
        }
      }
      last = n;

      if (PROBES.length) {
        try {
          const body = await page.evaluate(() => document.body.innerText);
          for (const p of PROBES) {
            console.log(`[观察者] ${ts()} 搜索评论「${p.slice(0, 12)}」：${body.includes(p) ? "可见" : "没看到"}`);
          }
        } catch (_) {}
      }

      if (ONCE) break;
      await sleep(INTERVAL);
    }
  } finally {
    await ctx.close().catch(() => {});
    if (tempProfile) fs.rmSync(tempProfile, { recursive: true, force: true });
  }
})().catch((e) => {
  console.error("[观察者] 出错：", e.message);
  process.exit(1);
});
