#!/usr/bin/env node
/**
 * 旁观者验证：不登录，读笔记的评论总数，并可选地在评论区里搜指定文本。
 *
 * 用法：
 *   node src/verify.js --url "https://xhslink.cn/o/XXXX"            # 只读评论数
 *   node src/verify.js --url "..." --probe "这句评论" --probe "那句"  # 顺带找句子
 *
 * 关键点：
 *   - 用一份**全新临时 profile** 启动 Chrome，不带任何登录态——发送号自己看到的计数不算证据。
 *   - 输出写 out/verify-<笔记id>.log，每行以 `[observer]` 开头，便于和发送端日志区分。
 */

const fs = require("fs");
const os = require("os");
const path = require("path");
const { chromium } = require("playwright-core");

const ROOT = path.resolve(__dirname, "..");
const CHROME = (() => {
  const fs = require("fs");
  const p = ["C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
             "C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe",
             "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe",
             "C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe"];
  for (const c of p) { try { if (fs.existsSync(c)) return c; } catch (_) {} }
  return p[0];
})();

function argAll(name) {
  const out = [];
  process.argv.forEach((a, i) => {
    if (a === name && process.argv[i + 1] && !process.argv[i + 1].startsWith("--")) out.push(process.argv[i + 1]);
  });
  return out;
}
function arg(name, def = null) {
  const v = argAll(name);
  return v.length ? v[v.length - 1] : def;
}

const URL_ = arg("--url");
const PROBES = argAll("--probe");
const SETTLE = Number(arg("--settle-sec", 8)) * 1000;

if (!URL_) {
  console.error("需要 --url <笔记地址>");
  process.exit(2);
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

(async () => {
  // 默认匿名（全新临时 profile）；--cdp 给一个已登录的浏览器端口时改用那个会话。
  // 匿名模式会被小红书按网络风控挡掉（300012），那种情况下用登录态观察。
  const CDP = arg("--cdp");
  let ctx, page, tempProfile = null;
  if (CDP) {
    const b = await chromium.connectOverCDP(CDP);
    ctx = b.contexts()[0];
    // 优先复用已经停在目标笔记上的标签页：反复新开会被弹回首页（token 与会话绑定）
    const noteKey = (URL_.match(/explore\/([0-9a-f]{16,})/) || [])[1];
    page = ctx.pages().find((x) => noteKey && x.url().includes(noteKey)) || null;
    if (page) {
      await page.bringToFront().catch(() => {});
    } else {
      page = await ctx.newPage();
      await page.bringToFront().catch(() => {});
    }
  } else {
    tempProfile = fs.mkdtempSync(path.join(os.tmpdir(), "xhs-observer-"));
    ctx = await chromium.launchPersistentContext(tempProfile, {
      executablePath: CHROME,
      headless: true,
      viewport: { width: 1280, height: 900 },
    });
    page = ctx.pages()[0] || (await ctx.newPage());
  }
  const result = { url: "", count: null, raw: null, hits: [] };

  try {
    // 复用标签页时已经在目标页，只刷新不重新导航
    const onNote = (URL_.match(/explore\/([0-9a-f]{16,})/) || [])[1];
    const already = onNote && page.url().includes(onNote);
    // 复用标签页时**不刷新**：小红书刷新会丢 xsec_token 被弹回首页
    // 有 --via 就总是重新导航：复用标签页不刷新会读到旧计数（踩过这个坑）
    const VIA_EARLY = arg("--via");
    if (VIA_EARLY) {
      await page.goto(VIA_EARLY, { waitUntil: "domcontentloaded", timeout: 45000 }).catch(() => {});
    } else if (!already) {
      await page.goto(URL_, { waitUntil: "domcontentloaded", timeout: 45000 });
    }
    await sleep(SETTLE);
    // 未登录时可能弹登录框，按 Esc 关掉（不影响读页面）
    await page.keyboard.press("Escape").catch(() => {});
    await sleep(800);

    // 评论区是懒加载的：.total 节点可能已经存在但文本为空，必须轮询到有内容
    let info = { raw: null, url: page.url() };
    for (let i = 0; i < 25; i++) {
      info = await page.evaluate(() => {
        const el = document.querySelector(".total");
        return { raw: el ? el.innerText.trim() : null, url: location.href };
      });
      if (info.raw && /\d/.test(info.raw)) break;
      await sleep(1000);
    }
    const VIA = arg("--via");
    for (let attempt = 1; attempt <= 3 && (!info.raw || !/\d/.test(info.raw)) && VIA; attempt++) {
      await page.goto(VIA, { waitUntil: "domcontentloaded", timeout: 45000 }).catch(() => {});
      await sleep(6000);
      for (let i = 0; i < 12; i++) {
        info = await page.evaluate(() => {
          const el = document.querySelector(".total");
          return { raw: el ? el.innerText.trim() : null, url: location.href };
        });
        if (info.raw && /\d/.test(info.raw)) break;
        await sleep(1000);
      }
      if (info.raw && /\d/.test(info.raw)) break;
      await sleep(15000);
    }
    if (!info.raw || !/\d/.test(info.raw)) {
      // 兜底：评论区可能是折叠的，滚一下再读一次
      for (let i = 0; i < 4; i++) {
        await page.mouse.wheel(0, 800);
        await sleep(800);
        info = await page.evaluate(() => {
          const el = document.querySelector(".total");
          return { raw: el ? el.innerText.trim() : null, url: location.href };
        });
        if (info.raw && /\d/.test(info.raw)) break;
      }
      console.error(`[debug] url=${page.url().slice(0, 80)} raw=${JSON.stringify(info.raw)}`);
    }
    result.url = info.url;
    result.raw = info.raw;
    const m = String(info.raw || "").match(/(\d+)/);
    result.count = m ? Number(m[1]) : null;

    if (PROBES.length) {
      // 滚动加载更多评论后再找
      for (let i = 0; i < 6; i++) {
        await page.mouse.wheel(0, 900);
        await sleep(600);
      }
      const body = await page.evaluate(() => document.body.innerText);
      result.hits = PROBES.map((t) => ({ text: t, found: body.includes(t) }));
    }
  } catch (e) {
    console.error("读取失败：", e.message.split("\n")[0]);
  } finally {
    await page.close().catch(() => {});
    if (tempProfile) {
      await ctx.close().catch(() => {});
      fs.rmSync(tempProfile, { recursive: true, force: true });
    } else {
      await ctx.browser().close().catch(() => {});
    }
  }

  const noteId = (result.url.match(/explore\/([0-9a-f]{16,})/) || [, "unknown"])[1];
  const logPath = path.join(ROOT, "out", `verify-${noteId}.log`);
  const tag = arg("--cdp") ? "observer-login" : "observer-anon";
  fs.mkdirSync(path.dirname(logPath), { recursive: true });
  const line = `[${tag}] ${new Date().toISOString()} count=${result.count} raw=${JSON.stringify(result.raw)}` +
    (result.hits.length ? " hits=" + JSON.stringify(result.hits) : "");
  fs.appendFileSync(logPath, line + "\n");

  console.log(line);
  if (result.count === null) process.exit(3);
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
