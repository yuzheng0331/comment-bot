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
const http = require("http");
const { spawn } = require("child_process");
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
const SKIP = Number(arg("--skip", 0));
const PROFILE = arg("--profile", "D:\\comment-bot\\profile");
const PORT = Number(arg("--port", 9333));
const CHROME_PATH = arg("--chrome", "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe");
const CDP_EXPLICIT = process.argv.includes("--cdp");
const CDP = arg("--cdp", `http://127.0.0.1:${PORT}`);
const MODE = arg("--send") ? "send" : arg("--probe") ? "probe" : "dry";
const WAIT_SEC = Number(arg("--wait-sec", 15));
const SUBMIT_WAIT_SEC = Number(arg("--submit-wait-sec", 10));
const READY_SELECTORS = ["[class*='comment-input']", "[class*='commentInput']", "[data-e2e='comment-item']"];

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

/** 探测调试端口是否已通（GET /json/version，1s 超时） */
function probePort(port) {
  return new Promise((resolve) => {
    const req = http.get(
      { host: "127.0.0.1", port, path: "/json/version", timeout: 1000 },
      (res) => { res.resume(); resolve(true); }
    );
    req.on("error", () => resolve(false));
    req.on("timeout", () => { req.destroy(); resolve(false); });
  });
}

/** 端口不通就用同一个 profile 拉起 Chrome；最多等 20 秒，还不通就退出码 5 */
async function ensureChromeRunning(port, profile, chromePath) {
  if (await probePort(port)) {
    console.log(`复用已有 Chrome（端口 ${port}）`);
    return;
  }

  // 探测不通先等 3 秒重探：可能是另一个进程正在拉起，别抢着 spawn
  await sleep(3000);
  if (await probePort(port)) {
    console.log(`等待其它进程拉起：端口 ${port} 已通，复用`);
    return;
  }

  spawn(
    chromePath,
    [
      `--remote-debugging-port=${port}`,
      `--user-data-dir=${profile}`,
      "--no-first-run",
      "--no-default-browser-check",
    ],
    { detached: true, stdio: "ignore" }
  ).unref();

  let flickered = false;
  const deadline = Date.now() + 20000;
  while (Date.now() < deadline) {
    await sleep(500);
    if (await probePort(port)) {
      if (await probePort(port)) {
        console.log(`已拉起 Chrome（端口 ${port}，profile ${profile}）`);
        return;
      }
      flickered = true; // 端口短暂通过又断开，像是别的进程拉起后又连不上
    }
  }
  if (flickered) {
    console.error("另一个进程已拉起，但连不上，检查端口是否被重新占用");
  } else {
    console.error("Chrome 没起来，检查 --chrome 路径或 profile 是否被占用");
  }
  process.exit(5);
}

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

/** 等评论区任一挂载候选出现（懒挂载，固定等待不够）。返回是否就绪。 */
async function waitCommentReady(page, selectors, timeoutMs) {
  try {
    await Promise.any(selectors.map((sel) => page.waitForSelector(sel, { timeout: timeoutMs })));
    return true;
  } catch (_) {
    return false;
  }
}

async function firstMatching(page, selectors) {
  for (const sel of selectors) {
    const el = await page.$(sel);
    if (el) return { el, sel };
  }
  return null;
}

/**
 * 挂载评论输入框。实测评论面板首屏多半已经是开的，真正缺的是编辑器没挂载。
 * 按顺序试选择器，普通 click（不 force）；最后才用评论图标兜底（force / dispatchEvent）。
 * 只在 --probe / --send 调用，--dry-run 不调用这个函数。
 */
async function mountCommentBox(page) {
  const steps = [
    { sel: "[class*='comment-input']" },
    { sel: "[class*='commentInput']" },
    { sel: "[class*='DraftEditor']" },
    { sel: "[data-e2e='feed-comment-icon']", fallback: true },
    { sel: "[data-e2e='video-comment']", fallback: true },
  ];
  for (let i = 0; i < steps.length; i++) {
    const { sel, fallback } = steps[i];
    const el = await page.$(sel);
    if (!el) {
      console.log(`第 ${i + 1} 步 ${sel}：未找到，跳过`);
      continue;
    }
    try {
      if (fallback) {
        try {
          await el.click({ force: true, timeout: 3000 });
        } catch (_) {
          await el.dispatchEvent("click").catch(() => {});
        }
      } else {
        await el.click({ timeout: 3000 });
      }
      console.log(`第 ${i + 1} 步：点了 ${sel}`);
    } catch (e) {
      console.log(`第 ${i + 1} 步 ${sel}：点击失败 ${e.message.split("\n")[0]}`);
      continue;
    }
    await sleep(1500);
    const n = await page.$$eval("[contenteditable='true']", (els) => els.length);
    if (n > 0) {
      console.log(`第 ${i + 1} 步后 editable=${n}，挂载成功`);
      return;
    }
  }
}

(async () => {
  if (!CDP_EXPLICIT) await ensureChromeRunning(PORT, PROFILE, CHROME_PATH);
  const browser = await chromium.connectOverCDP(CDP);
  const ctx = browser.contexts()[0];
  const page = await ctx.newPage();
  page.setDefaultTimeout(15000);
  // 多进程并发时新开的标签页在后台，会被节流导致页面渲染不全；先把这一页切到前台再导航
  await page.bringToFront().catch(() => {});

  await page.goto(URL_, { waitUntil: "domcontentloaded" });
  const waitStart = Date.now();
  const ready = await waitCommentReady(page, READY_SELECTORS, WAIT_SEC * 1000);
  const waitedSec = ((Date.now() - waitStart) / 1000).toFixed(1);
  if (!ready) {
    console.error(`页面 ${WAIT_SEC} 秒内没出现评论区（可能是账号/视频限制）`);
    process.exit(3);
  }
  console.log(`评论区已就绪（等待 ${waitedSec}s）`);

  if (MODE === "probe") {
    await mountCommentBox(page);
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

  let keepOpen = false;
  const allTexts = loadTexts(FILE);
  // 短链（v.douyin.com/xxx）里没有视频 id，必须用导航后的真实地址；
  // 否则所有短链视频的已发记录都会落到 sent-unknown.txt，跨视频互相串味。
  const resolvedUrl = page.url() || URL_;
  const postId =
    (resolvedUrl.match(/video\/(\d{5,})/) || resolvedUrl.match(/(\d{9,})/) || [])[1] || "unknown";
  const sentFile = path.join(ROOT, "out", `sent-${postId}.txt`);
  const sentSet = new Set(
    fs.existsSync(sentFile) ? fs.readFileSync(sentFile, "utf8").split(/\r?\n/).filter(Boolean) : []
  );

  const skipCount = Math.min(SKIP, allTexts.length);
  let recordSkipped = 0;
  const afterRecord = allTexts.slice(skipCount).filter((t) => {
    if (sentSet.has(t)) {
      console.log(`跳过已发：${t}`);
      recordSkipped++;
      return false;
    }
    return true;
  });
  const texts = afterRecord.slice(0, LIMIT > 0 ? LIMIT : undefined);
  console.log(`共 ${allTexts.length} 条 / 记录跳过 ${recordSkipped} 条 / --skip 跳过 ${skipCount} 条 / 本次将发 ${texts.length} 条`);

  const cfg = CFG[PLATFORM];
  if (!cfg) {
    console.error(`platforms.json 里没有 ${PLATFORM}`);
    process.exit(2);
  }

  let box = await firstMatching(page, cfg.commentBox);
  if (!box && MODE === "send") {
    await mountCommentBox(page);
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
      continue;    }
    if (wait) await sleep(wait);
    // 多进程并发时，后台标签页会被浏览器节流，元素“不可交互”导致点击超时；先切到前台
    await page.bringToFront().catch(() => {});
    if (i === 0) console.log("前台化：ok");
    // 点输入框的随机位置，不总是正中
    const rect = await box.el.boundingBox();
    await page.mouse.move(rand(200, 1100), rand(200, 700), { steps: 8 });
    await page.mouse.click(rect.x + rand(10, rect.width - 10), rect.y + rand(4, rect.height - 4));
    await page.keyboard.insertText(t);
    await sleep(rand(300, 900));

    const editorText = () => page.$eval(".public-DraftEditor-content", (el) => el.innerText).catch(() => "");

    // 实测：提交比固定 1.5s 慢（曾误判失败，5 分钟后编辑器其实已空）。
    // 改成轮询编辑器是否清空，最多等 SUBMIT_WAIT_SEC 秒，不再固定等一次就判定。
    await page.keyboard.press("Enter");
    const pollStart = Date.now();
    let cleared = !(await editorText()).trim();
    while (!cleared && Date.now() - pollStart < SUBMIT_WAIT_SEC * 1000) {
      await sleep(400);
      cleared = !(await editorText()).trim();
    }
    const waitedSec = ((Date.now() - pollStart) / 1000).toFixed(1);

    if (!cleared) {
      const shot = path.join(ROOT, "out", `after-submit-${Date.now()}.png`);
      await page.screenshot({ path: shot, fullPage: false });
      // 检测是不是弹了人机验证：那种情况下必须把页面留给用户填验证码，不能关掉
      const needVerify = await page
        .evaluate(() => /接收短信验证码|获取验证码|为确保是本人操作/.test(document.body.innerText))
        .catch(() => false);
      if (needVerify) {
        keepOpen = true;
        console.error(`[${i + 1}/${texts.length}] 需要短信验证：页面已保留，请在浏览器窗口里完成验证后重跑`);
      } else {
        console.error(`[${i + 1}/${texts.length}] 提交未确认（编辑器 ${SUBMIT_WAIT_SEC} 秒未清空），截图 ${shot}`);
      }
      console.error(`文本：${t}`);
      break;
    }
    fs.appendFileSync(sentFile, t + "\n");
    console.log(`[${i + 1}/${texts.length}] 已提交（等待 ${waitedSec}s）：${t}`);
    await sleep(1200);
  }

  if (!keepOpen) await page.close();
  await browser.close();
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
