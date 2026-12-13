#!/usr/bin/env node
/**
 * 采集笔记评论区已有的评论文本，作为“盖楼”文案池。
 *
 * 盖楼的真实做法之一就是复制评论区现成的话——这样文本侧完全没有生成痕迹。
 *
 * 用法：
 *   node src/harvest.js --url "<笔记完整地址>" --cdp http://127.0.0.1:9335 --count 60 --out out/harvest.jsonl
 *
 * 过滤：长度 5–40 字、不含 @/链接/纯表情、去掉昵称行与“时间·地区/赞/回复”尾巴。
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
const CDP = arg("--cdp", "http://127.0.0.1:9335");
const COUNT = Number(arg("--count", 60));
const OUT = arg("--out", path.join(ROOT, "out", "harvest.jsonl"));
const SCROLLS = Number(arg("--scrolls", 12));

if (!URL_) {
  console.error("需要 --url");
  process.exit(2);
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

/** 评论条目里通常有三段：昵称 / 正文 / 时间·地区+赞/回复。只保留正文。 */
function extractBody(raw) {
  const lines = String(raw || "")
    .split("\n")
    .map((s) => s.trim())
    .filter(Boolean);
  if (lines.length < 2) return null;
  // 去掉第一行（昵称）和最后两行（时间地点、赞/回复按钮区）
  const body = lines.slice(1).filter((l) => !/^(赞|回复|分享|收藏|\d+)$/.test(l) && !/小时前|分钟前|天前|昨天|前天|·/.test(l));
  const text = body.join(" ").trim();
  return text || null;
}

function clean(text) {
  if (!text) return null;
  const t = text
    .replace(/\s+/g, " ")
    .replace(/^回复\s*@?\S+\s*[:：]?\s*/, "")
    .trim();
  const minLen = Number(arg("--min-len", 3));
  if (t.length < minLen || t.length > 60) return null;
  if (/https?:\/\//.test(t)) return null;
  if (/@[^\s]+/.test(t)) return null;
  if (!/[\u4e00-\u9fff]/.test(t)) return null; // 至少要有一个汉字
  return t;
}

(async () => {
  const browser = await chromium.connectOverCDP(CDP);
  const ctx = browser.contexts()[0];
  const noteKey = (URL_.match(/explore\/([0-9a-f]{16,})/) || [])[1];
  let page = ctx.pages().find((p) => noteKey && p.url().includes(noteKey));
  if (!page) {
    page = await ctx.newPage();
    await page.goto(URL_, { waitUntil: "domcontentloaded", timeout: 60000 });
    await sleep(9000);
  }
  await page.bringToFront().catch(() => {});

  // 滚到评论区加载更多
  await page.mouse.move(640, 400).catch(() => {});
  for (let i = 0; i < SCROLLS; i++) {
    await page.mouse.wheel(0, 900);
    await sleep(700);
  }

  const raws = await page.evaluate(() =>
    [...document.querySelectorAll("[class*='comment-item'], [class*='commentItem']")].map((e) => e.innerText)
  );

  // 只抄“别人写的”：把自己发过的文本从候选里剔掉。
  // 盖楼的人不挑不拣，所以这里**不去重**——同一句可以反复发。
  const ours = new Set();
  for (const f of fs.readdirSync(path.join(ROOT, "out")).filter((n) => n.startsWith("sent-"))) {
    for (const line of fs.readFileSync(path.join(ROOT, "out", f), "utf8").split(/\r?\n/)) {
      const s = line.trim();
      if (!s) continue;
      try { ours.add(JSON.parse(s)); } catch { ours.add(s); }
    }
  }
  const norm = (x) => x.replace(/[\s，。！？、,.!?~]/g, "");
  const oursNorm = new Set([...ours].map(norm));

  const out = [];
  let skippedOurs = 0;
  for (const r of raws) {
    const t = clean(extractBody(r));
    if (!t) continue;
    if (oursNorm.has(norm(t))) { skippedOurs++; continue; }
    out.push(t);
    if (out.length >= COUNT) break;
  }
  if (skippedOurs) console.log(`跳过自己发过的 ${skippedOurs} 条`);

  fs.mkdirSync(path.dirname(OUT), { recursive: true });
  fs.writeFileSync(OUT, out.map((t) => JSON.stringify(t)).join("\n") + (out.length ? "\n" : ""), "utf8");
  console.log(`条目 ${raws.length} → 可用 ${out.length} 条，写入 ${OUT}`);
  for (const t of out.slice(0, 5)) console.log("  ·", t);

  await browser.close().catch(() => {});
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
