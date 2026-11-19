#!/usr/bin/env node
/**
 * 打开豆包网页版，把口令丢给它，等生成结束，把回复正文按行写出来。
 *
 * 用法：
 *   node src/gen-doubao.js --probe --cdp http://127.0.0.1:9222    先看页面结构
 *   node src/gen-doubao.js --cdp http://127.0.0.1:9222 --prompt out/prompt.txt --out out/doubao.txt
 *
 * 前提：Chrome 以 --remote-debugging-port=<端口> 启动，且这个 profile 里已登录豆包。--cdp 默认 http://127.0.0.1:9222。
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

const PROBE = !!arg("--probe");
const PROMPT_FILE = arg("--prompt");
const OUT_FILE = arg("--out", path.join(ROOT, "out", "doubao.txt"));
const CDP = arg("--cdp", "http://127.0.0.1:9222");
const SETTLE_MS = Number(arg("--settle-sec", 4)) * 1000;
const MAX_MS = Number(arg("--max-sec", 180)) * 1000;

const INPUT = ["textarea", "div[contenteditable='true']", "[contenteditable='plaintext-only']"];
// 探测确认（2026-11-20，真实豆包网页版）：AI 回复的叶子容器类名是
// container-xxxxx（CSS module 哈希后缀），嵌在 receiveMessage-xxxxx 消息行里；
// 取最后一个匹配元素即最新一条回复、且不含时间戳/追问建议文本。
const REPLY = ["[class*='receiveMessage'] [class*='container-']"];

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function firstMatching(page, sels) {
  for (const s of sels) {
    const el = await page.$(s);
    if (el) return { el, sel: s };
  }
  return null;
}

(async () => {
  const browser = await chromium.connectOverCDP(CDP);
  const ctx = browser.contexts()[0];
  const page = await ctx.newPage();
  page.setDefaultTimeout(20000);
  await page.goto("https://www.doubao.com/chat/", { waitUntil: "domcontentloaded" });
  await sleep(4000);

  if (PROBE) {
    const found = await page.evaluate(() => {
      const pick = (el) => ({
        tag: el.tagName.toLowerCase(),
        cls: (el.className || "").toString().slice(0, 70),
        ph: el.getAttribute("placeholder"),
        testid: el.getAttribute("data-testid"),
      });
      return {
        url: location.href,
        title: document.title,
        loggedIn: !document.body.innerText.includes("登录"),
        inputs: [...document.querySelectorAll("textarea,[contenteditable]")].map(pick),
        blocks: [...document.querySelectorAll("div[class]")]
          .filter((e) => /markdown|message|chat/i.test(e.className.toString()))
          .slice(0, 15).map(pick),
      };
    });
    console.log(JSON.stringify(found, null, 2));
    await page.close();
    await browser.close();
    return;
  }

  if (!PROMPT_FILE) {
    console.error("需要 --prompt <文件>，里面是完整提示词");
    process.exit(2);
  }
  const prompt = fs.readFileSync(PROMPT_FILE, "utf8").trim();

  const input = await firstMatching(page, INPUT);
  if (!input) {
    console.error("找不到输入框，先跑 --probe");
    process.exit(3);
  }
  await input.el.click();
  await page.keyboard.insertText(prompt);
  await page.keyboard.press("Enter");

  // 生成结束的判据：回复文本连续 SETTLE_MS 没变化，且已经够长
  const t0 = Date.now();
  let last = "";
  let stableSince = Date.now();
  let text = "";
  while (Date.now() - t0 < MAX_MS) {
    await sleep(1000);
    const blocks = await page.$$(REPLY.join(","));
    text = "";
    if (blocks.length) {
      text = (await blocks[blocks.length - 1].innerText()).trim();
    }
    if (text !== last) {
      last = text;
      stableSince = Date.now();
    } else if (text.length > 30 && Date.now() - stableSince >= SETTLE_MS) {
      break;
    }
  }

  if (!text) {
    console.error("没抓到回复正文，先跑 --probe 确认 REPLY 选择器");
    await page.close();
    await browser.close();
    process.exit(4);
  }

  const lines = text.split(/\r?\n/).map((s) => s.trim()).filter(Boolean);
  fs.mkdirSync(path.dirname(OUT_FILE), { recursive: true });
  fs.writeFileSync(OUT_FILE, lines.join("\n"), "utf8");
  console.log(`抓取 ${lines.length} 行，写入 ${OUT_FILE}`);
  for (const l of lines.slice(0, 5)) console.log("  ·", l);

  await page.close();
  await browser.close();
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
