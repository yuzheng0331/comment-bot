#!/usr/bin/env node
/**
 * 连接本机 Chrome（CDP），把 out/*.jsonl 里的评论文本按顺序发出去。
 *
 * 三种模式：
 *   --probe    打开帖子页，列出页面上所有可能可以输入评论的元素，供填 src/platforms.json
 *   --dry-run  默认。只打印“将要发什么、间隔多少”，不动页面
 *   --send     真的输入并发送
 *
 * 前提：Chrome 以调试端口启动，并且已经在这个 profile 里登录过目标站点：
 *   & "C:\Program Files\Google\Chrome\Application\chrome.exe" `
 *     --remote-debugging-port=9222 --user-data-dir=D:\comment-bot\profile
 */
const fs = require("fs");
const path = require("path");
const { chromium } = require("playwright-core");

const ROOT = path.resolve(__dirname, "..");
const CFG = JSON.parse(fs.readFileSync(path.join(__dirname, "platforms.json"), "utf8"));

function arg(name, def = null) {
  const i = process.argv.indexOf(name);
  if (i === -1) return def;
  const next = process.argv[i + 1];
  return next && !next.startsWith("--") ? next : true;
}

const URL_ = arg("--url");
const PLATFORM = arg("--platform", "douyin");
const FILE = arg("--file");
const MEAN = Number(arg("--mean-sec", 45));      // 指数分布均值
const LONGCHANCE = Number(arg("--long-chance", 0.05));
const LONGSEC = Number(arg("--long-sec", 300));
const LIMIT = Number(arg("--limit", 0));
const CDP = arg("--cdp", "http://127.0.0.1:9222");
const MODE = arg("--send") ? "send" : arg("--probe") ? "probe" : "dry";

if (!URL_) {
  console.error("需要 --url <帖子地址>");
  process.exit(2);
}
if (MODE !== "probe" && !FILE) {
  console.error("需要 --file <out/comments-*.jsonl>");
  process.exit(2);
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const expDelay = (mean) => Math.round(-Math.log(1 - Math.random()) * mean * 1000);
const rand = (a, b) => a + Math.random() * (b - a);

/** 发布前“摸鱼”：另开一页随便翻几下，再回来，模拟人先看再评论 */
async function warmup(ctx, idleSec) {
  const tab = await ctx.newPage();
  try {
    await tab.goto("https://www.douyin.com/", { waitUntil: "domcontentloaded" });
    const rounds = Math.max(2, Math.round(idleSec / 3));
    for (let i = 0; i < rounds; i++) {
      await sleep(rand(1200, 2600));
      await tab.mouse.move(rand(200, 1100), rand(200, 700));
      await tab.mouse.wheel(0, rand(300, 900));
    }
    console.log(`摸鱼 ${rounds} 轮完成`);
  } catch (e) {
    console.log(`摸鱼跳过：${e.message.split("\n")[0]}`);
  } finally {
    await tab.close();
  }
}

function loadTexts(p) {
  return fs.readFileSync(p, "utf8")
    .split(/\r?\n/).filter(Boolean)
    .map((l) => JSON.parse(l).text);
}

async function firstMatching(page, selectors) {
  for (const sel of selectors) {
    const el = await page.$(sel);
    if (el) return { el, sel };
  }
  return null;
}

/**
 * 评论框首屏不一定渲染，先点开评论面板（图标常被判定为不可见，强制点/派发事件绕过）。
 * 只在 --probe / --send 调用，--dry-run 不调用这个函数。
 * 只允许点评论图标，不用宽选择器兜底（避免误点「关注」等控件）。
 */
async function openCommentPanel(page) {
  const openers = ["[data-e2e='feed-comment-icon']", "[data-e2e='video-comment']"];
  for (const sel of openers) {
    const el = await page.$(sel);
    if (!el) continue;
    try {
      await el.click({ force: true, timeout: 3000 });
      console.log(`点了评论图标：${sel}`);
    } catch (_) {
      await el.dispatchEvent("click").catch(() => {});
      console.log(`点了评论图标（dispatchEvent 兜底）：${sel}`);
    }
    await sleep(2000);
  }
}

(async () => {
  const browser = await chromium.connectOverCDP(CDP);
  const ctx = browser.contexts()[0];
  const page = await ctx.newPage();
  page.setDefaultTimeout(15000);

  await page.goto(URL_, { waitUntil: "domcontentloaded" });
  await sleep(3000);

  if (MODE === "probe") {
    await openCommentPanel(page);
    const found = await page.evaluate(() => {
      const pick = (el) => ({
        tag: el.tagName.toLowerCase(),
        cls: (el.className || "").toString().slice(0, 80),
        role: el.getAttribute("role"),
        ph: el.getAttribute("placeholder"),
        label: el.getAttribute("aria-label"),
        text: (el.innerText || "").trim().slice(0, 40),
      });
      return {
        editable: [...document.querySelectorAll("[contenteditable='true'], textarea")].map(pick),
        buttons: [...document.querySelectorAll("button, [role='button']")].map(pick).slice(0, 40),
        title: document.title,
      };
    });
    console.log(JSON.stringify(found, null, 2));
    await page.close();
    await browser.close();
    return;
  }

  const texts = loadTexts(FILE).slice(0, LIMIT > 0 ? LIMIT : undefined);
  const cfg = CFG[PLATFORM];
  if (!cfg) {
    console.error(`platforms.json 里没有 ${PLATFORM}`);
    process.exit(2);
  }

  let box = await firstMatching(page, cfg.commentBox);
  if (!box && MODE === "send") {
    await openCommentPanel(page);
    box = await firstMatching(page, cfg.commentBox);
  }
  if (!box) {
    if (MODE === "dry") {
      console.error("评论框需先展开（--dry-run 不点击，请先跑 --probe）");
    } else {
      console.error(`找不到评论输入框，选择器：${cfg.commentBox.join(" | ")}。先跑 --probe。`);
    }
    process.exit(3);
  }

  console.log(`模式 ${MODE}，平台 ${PLATFORM}，共 ${texts.length} 条，均值 ${MEAN}s`);
  if (MODE === "send") await warmup(ctx, Number(arg("--idle-sec", 8)));
  for (let i = 0; i < texts.length; i++) {
    const t = texts[i];
    const wait = i === 0 ? 0 : Math.random() < LONGCHANCE ? LONGSEC * 1000 : expDelay(MEAN);
    if (MODE === "dry") {
      console.log(`[${i + 1}/${texts.length}] 等 ${Math.round(wait / 1000)}s → ${t}`);
      continue;
    }
    if (wait) await sleep(wait);
    // 点输入框的随机位置，不总是正中
    const rect = await box.el.boundingBox();
    await page.mouse.move(rand(200, 1100), rand(200, 700), { steps: 8 });
    await page.mouse.click(rect.x + rand(10, rect.width - 10), rect.y + rand(4, rect.height - 4));
    await page.keyboard.insertText(t);
    await sleep(rand(300, 900));
    const btn = await firstMatching(page, cfg.submitButton);
    if (!btn) {
      console.error(`第 ${i + 1} 条：找不到发送按钮，停下。已发 ${i} 条。`);
      break;
    }
    await btn.el.click();
    // 服务端确认：等到页面上真出现这条文字才算发出去；点成功≠发成功
    let confirmed = false;
    try {
      await page.waitForFunction(
        (t) => document.body.innerText.includes(t),
        t,
        { timeout: 8000 },
      );
      confirmed = true;
    } catch (_) {
      confirmed = false;
    }
    if (!confirmed) {
      const shot = path.join(ROOT, "out", `unconfirmed-${Date.now()}.png`);
      await page.screenshot({ path: shot, fullPage: false });
      console.error(`[${i + 1}/${texts.length}] 未确认：页面 8s 内没出现这条评论。已停下，截图 ${shot}`);
      console.error(`文本：${t}`);
      break;
    }
    console.log(`[${i + 1}/${texts.length}] 已确认：${t}`);
    await sleep(1200);
  }

  await page.close();
  await browser.close();
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
