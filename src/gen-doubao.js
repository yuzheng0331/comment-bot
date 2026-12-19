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
// 探测确认（2026-11-20，真实豆包网页版，CDP 9333，诊断命令见 reports/T-111.md）：
// 回复消息行容器类名是 receiveMessage-xxxxx，取最后一个即最新一条回复；
// 回复正文被拆成多个 container-xxxxx（CSS module 哈希后缀）子块，需按顺序全部拼接，
// 只取 blocks[blocks.length-1] 会漏掉长回复的前面部分。
const REPLY_CONTAINER = "[class*='receiveMessage']";
const REPLY_BLOCK = "[class*='container-']";
// 探测确认（2026-11-20，CDP 9333）：新对话按钮 data-testid="create_conversation_button"；
// 退化方案按文案匹配「新对话」等文本兜底。
const NEW_CHAT_TEXTS = ["新对话", "新建对话", "新的对话", "新建会话"];

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function firstMatching(page, sels) {
  for (const s of sels) {
    const el = await page.$(s);
    if (el) return { el, sel: s };
  }
  return null;
}

async function startNewChat(page) {
  const ok = await page.evaluate((texts) => {
    const el =
      document.querySelector("[data-testid='create_conversation_button']") ||
      [...document.querySelectorAll("button, a, div[role='button'], span")].find((e) => {
        const t = (e.innerText || "").trim();
        return t.length > 0 && t.length < 12 && texts.some((x) => t.includes(x));
      });
    if (el) {
      el.click();
      return true;
    }
    return false;
  }, NEW_CHAT_TEXTS);
  await sleep(1500);
  if (ok) console.log("新对话：成功");
  else console.warn("新对话：失败（未找到入口，继续用当前对话，可能复用历史导致短回复）");
  return ok;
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

  // 先看登没登录：没登录的话发了也没人回，别白等 3 分钟
  const loggedIn = await page.evaluate(() => !document.body.innerText.includes("登录"));
  if (!loggedIn) {
    console.error("NOT_LOGGED_IN: 豆包未登录。请在弹出的豆包窗口里扫码登录，然后再点一次「豆包写文案」");
    await page.close();
    await browser.close();
    process.exit(5);
  }

  await startNewChat(page);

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
  const typed = await page.evaluate(() => {
    const ed = document.querySelector('[contenteditable="true"]');
    return ed ? (ed.innerText || "").trim().length : 0;
  });
  if (!typed) {
    console.log("insertText 没进编辑器，改逐键输入");
    await page.keyboard.type(prompt, { delay: 5 });
  }
  await page.keyboard.press("Enter");

  // 生成结束的判据：回复文本连续 SETTLE_MS 没变化，且已经够长
  const t0 = Date.now();
  let last = "";
  let stableSince = Date.now();
  let text = "";
  while (Date.now() - t0 < MAX_MS) {
    await sleep(1000);
    // 探测确认（2026-11-20，CDP 9333）：container-xxx 会命中嵌套的外层包裹 div
    // （同一段文字被 wrapper 和内层重复匹配），必须只取不含下级 container- 的叶子节点，
    // 否则同一段话会被拼接 3~4 遍。
    text = await page.evaluate(
      ({ containerSel, blockSel }) => {
        const containers = [...document.querySelectorAll(containerSel)];
        if (!containers.length) return "";
        const last = containers[containers.length - 1];
        const blocks = [...last.querySelectorAll(blockSel)].filter((b) => !b.querySelector(blockSel));
        return blocks.map((b) => b.innerText.trim()).filter(Boolean).join("\n");
      },
      { containerSel: REPLY_CONTAINER, blockSel: REPLY_BLOCK }
    );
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
  const lens = lines.map((l) => l.length);
  const minLen = lens.length ? Math.min(...lens) : 0;
  const maxLen = lens.length ? Math.max(...lens) : 0;
  console.log(`抓取 ${lines.length} 行，写入 ${OUT_FILE}`);
  console.log(`最短 ${minLen} 字，最长 ${maxLen} 字`);
  for (const l of lines.slice(0, 5)) console.log("  ·", l);

  await page.close();
  await browser.close();
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
