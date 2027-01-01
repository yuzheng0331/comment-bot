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

// 旁观者读数：发送号自己的计数不算证据（会被“仅自己可见”骗过）。
// 给 --observer-cdp 就在开跑前、每 N 条、结束时各读一次，写进日志。
const OBSERVER_CDP = arg("--observer-cdp", null);
const OBSERVER_VIA = arg("--observer-via", null);
const OBS_EVERY = Number(arg("--obs-every", 10));
function observerCount() {
  if (!OBSERVER_CDP) return null;
  try {
    const out = require("child_process").execFileSync(
      process.execPath,
      [path.join(__dirname, "verify.js"), "--url", URL_, "--cdp", String(OBSERVER_CDP), ...(OBSERVER_VIA ? ["--via", String(OBSERVER_VIA)] : [])],
      { cwd: path.resolve(__dirname, ".."), encoding: "utf8", timeout: 180000 }
    );
    const m = out.match(/count=(\d+)/);
    return m ? Number(m[1]) : null;
  } catch (_) {
    return null;
  }
}

const LONGSEC = Number(arg("--long-sec", 300));
const LIMIT = Number(arg("--limit", 0));
const SKIP = Number(arg("--skip", 0));
const PROFILE = arg("--profile", "D:\\comment-bot\\profile");
const PORT = Number(arg("--port", 9333));
const CHROME_DEFAULT = (() => {
  const fs = require("fs");
  const p = ["C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
             "C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe",
             "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe",
             "C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe"];
  for (const c of p) { try { if (fs.existsSync(c)) return c; } catch (_) {} }
  return p[0];
})();
const CHROME_PATH = arg("--chrome", CHROME_DEFAULT);
const CDP_EXPLICIT = process.argv.includes("--cdp");
const CDP = arg("--cdp", `http://127.0.0.1:${PORT}`);
const MODE = arg("--send") ? "send" : arg("--probe") ? "probe" : "dry";
const WAIT_SEC = Number(arg("--wait-sec", 15));
const SUBMIT_WAIT_SEC = Number(arg("--submit-wait-sec", 10));
// 每 N 秒抽查一次外部评论数（按时间，不按条数）；连续 N 次不涨就判定被丢弃（0 = 关闭）
const STALL_SEC = Number(arg("--stall-sec", 180));
const STALL_MISSES = Number(arg("--stall-misses", 2));
// 输入方式：keys = 逐键输入（默认，有真实按键事件）；insert = 整段插入（快，但无按键事件，抖音会静默丢弃）
const TYPE_MODE = arg("--type-mode", "keys");
// 成簇节奏：真人是「连发几条 → 停一阵」，不是匀速。默认开启。
const BURST = arg("--burst", "on") !== "off";
const BURST_MIN = Number(arg("--burst-min", 5));
const BURST_MAX = Number(arg("--burst-max", 10));
const GAP_MIN = Number(arg("--gap-min", 3));
const GAP_MAX = Number(arg("--gap-max", 9));
const IDLE_MIN = Number(arg("--idle-min", 25));
const IDLE_MAX = Number(arg("--idle-max", 120));
const READY_SELECTORS = ["[class*='comment-input']", "[class*='commentInput']", "[data-e2e='comment-item']"];
// 小红书的评论框/计数和抖音完全不同，就绪判据要跟着平台走
const XHS_READY_SELECTORS = [".content-input", ".total", "[class*='comment-item']"];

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
    .map((l) => JSON.parse(l).text.replace(/\r?\n/g, " ").trim()).filter(Boolean);
}

/** 等评论区任一挂载候选出现（懒挂载，固定等待不够）。返回是否就绪。 */
async function waitCommentReady(page, selectors, timeoutMs) {
  try {
    const list = PLATFORM === "xhs" ? XHS_READY_SELECTORS : selectors;
    await Promise.any(list.map((sel) => page.waitForSelector(sel, { timeout: timeoutMs, state: "attached" })));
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

/** 另开一页读视频的评论总数；失败返回 null。用于判断“发出去”到底有没有落地。 */
async function readCommentCount(ctx, url) {
  const q = await ctx.newPage();
  try {
    await q.bringToFront().catch(() => {});
    await q.goto(url, { waitUntil: "domcontentloaded" });
    await q.waitForSelector("[data-e2e='feed-comment-icon']", { state: "attached", timeout: 20000 }).catch(() => {});
    await new Promise((r) => setTimeout(r, 1500));
    const raw = await q.$eval("[data-e2e='feed-comment-icon']", (e) => (e.innerText || "").trim()).catch(() => "");
    const m = raw.match(/^([\d.]+)\s*(万)?$/);
    if (!m) return null;
    return m[2] ? Math.round(Number(m[1]) * 10000) : Math.round(Number(m[1]));
  } catch (_) {
    return null;
  } finally {
    await q.close().catch(() => {});
  }
}

async function mountCommentBox(page) {
  // 图文作品（/note/）的评论输入框藏在侧栏的「评论(27)」标签后面，先把它点开。
  // 视频页没有这个标签，匹配不到就自然跳过。用 JS 直接点，避免选择器因重渲染失效。
  const tabClicked = await page
    .evaluate(() => {
      const hit = [...document.querySelectorAll("div,span,button")].find(
        (e) => /^评论\(\d+\)$/.test((e.innerText || "").trim()) && e.getBoundingClientRect().width > 20
      );
      if (!hit) return false;
      hit.click();
      return true;
    })
    .catch(() => false);
  if (tabClicked) {
    await page.waitForTimeout(1500);
    console.log("点了侧栏的「评论(N)」标签");
  }
  // 图文作品：先切到「评论(N)」标签。必须按元素中心的真实鼠标点击——
  // 用 DOM.click() 或 locator.click() 在这个页面上都不生效（React 只认真实坐标事件）。
  try {
    // 侧栏是后渲染的，先等「评论(N)」出现，否则会误判成“没有标签”
    await page
      .waitForFunction(
        () =>
          [...document.querySelectorAll("div,span")].some((e) =>
            /^评论\(\d+\)$/.test((e.innerText || "").trim())
          ),
        { timeout: 15000 }
      )
      .catch(() => {});
    const rect = await page.evaluate(() => {
      const el = [...document.querySelectorAll("div,span")].find(
        (e) => /^评论\(\d+\)$/.test((e.innerText || "").trim())
      );
      if (!el) return null;
      const r = el.getBoundingClientRect();
      return { x: Math.round(r.x + r.width / 2), y: Math.round(r.y + r.height / 2) };
    });
    if (rect) {
      await page.mouse.click(rect.x, rect.y);
      await page.waitForTimeout(2000);
      console.log("切到「评论(N)」标签");
    }
  } catch (_) {}
  // 真正可点的是占位文案本身（外层容器常是 0×0）。图文页在右侧评论面板里。
  const placeholderHit = await page
    .evaluate(() => {
      const hit = [...document.querySelectorAll("div,span")].find((e) => {
        const t = (e.innerText || "").trim();
        const r = e.getBoundingClientRect();
        return (t === "留下你的精彩评论吧" || t === "说点什么...") && r.width > 40 && r.height > 10;
      });
      if (!hit) return false;
      hit.click();
      return true;
    })
    .catch(() => false);
  if (placeholderHit) {
    await page.waitForTimeout(1200);
    console.log("点了评论框占位文案");
  }
  const steps = [
    { sel: "[class*='comment-input']" },
    { sel: "[class*='commentInput']" },
    { sel: "[class*='DraftEditor']" },
    { sel: "[data-e2e='feed-comment-icon']", fallback: true },
    { sel: "[data-e2e='video-comment']", fallback: true },
  ];
  for (let i = 0; i < steps.length; i++) {
    const { sel, fallback } = steps[i];
    // 同一选择器常匹配到多个：外层包裹是 0×0，真正可点的是有尺寸的那个。
    // 取面积最大的一个，避免点空。
    const box = await page
      .$$eval(sel, (els) =>
        els
          .map((e, idx) => {
            const r = e.getBoundingClientRect();
            return { idx, area: Math.round(r.width) * Math.round(r.height) };
          })
          .sort((a, b) => b.area - a.area)[0] || null
      )
      .catch(() => null);
    if (!box) {
      console.log(`第 ${i + 1} 步 ${sel}：未找到，跳过`);
      continue;
    }
    const el = (await page.$$(sel))[box.idx];
    try {
      if (fallback || box.area === 0) {
        try {
          await el.click({ force: true, timeout: 3000 });
        } catch (_) {
          await el.dispatchEvent("click").catch(() => {});
        }
      } else {
        await el.click({ timeout: 3000 });
      }
      console.log(`第 ${i + 1} 步：点了 ${sel}（面积 ${box.area}）`);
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
  // 抖音是 /video/<数字>；小红书是 /explore/<24 位十六进制>，旧写法会只截到中间的数字段，
  // 导致两条不同笔记共用同一个记录文件。
  const postId =
    (resolvedUrl.match(/video\/(\d{5,})/) ||
      resolvedUrl.match(/explore\/([0-9a-f]{16,})/) ||
      resolvedUrl.match(/discovery\/item\/([0-9a-f]{16,})/) ||
      resolvedUrl.match(/(\d{9,})/) || [])[1] || "unknown";
  // --record-suffix：给一次性实验单独开记录文件，避免历史记录把要重复发的文案整条跳过
  const REC_SUFFIX = arg("--record-suffix", "");
  const sentFile = path.join(ROOT, "out", `sent-${postId}${REC_SUFFIX ? "-" + REC_SUFFIX : ""}.txt`);
  // pending：提交前先落盘。崩溃时“已提交但未确认”的那条也在里面，
  // 启动时并入已发集合 → 宁可漏发一条，也不重复发。
  const pendingFile = path.join(ROOT, "out", `pending-${postId}${REC_SUFFIX ? "-" + REC_SUFFIX : ""}.txt`);
  // 记录文件每行一个 JSON 字符串：评论文本里可能含换行，裸文本按行读写会串行。
  // 兼容旧文件：解析失败就当裸文本。
  const readLines = (f) =>
    fs.existsSync(f)
      ? fs.readFileSync(f, "utf8").split(/\r?\n/).filter(Boolean).map((l) => {
          try { return JSON.parse(l); } catch { return l; }
        })
      : [];
  const confirmed = readLines(sentFile);
  const pending = readLines(pendingFile).filter((x) => !confirmed.includes(x));
  if (pending.length) console.log(`上次有 ${pending.length} 条提交后未确认，按已发处理（避免重复）`);
  const sentSet = new Set([...confirmed, ...pending]);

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
  let burstLeft = 0;
  let lastCount = null;
  let lastCheckAt = Date.now();
  let stallHits = 0;
  let ordered = afterRecord;
  if (arg("--shuffle", "on") !== "off") {
    ordered = afterRecord.slice();
    for (let i = ordered.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      [ordered[i], ordered[j]] = [ordered[j], ordered[i]];
    }
  }
  const texts = ordered.slice(0, LIMIT > 0 ? LIMIT : undefined);
  if (OBSERVER_CDP) console.log(`[observer] 开跑前: ${observerCount()} 条`);
  console.log(`共 ${allTexts.length} 条 / 记录跳过 ${recordSkipped} 条 / --skip 跳过 ${skipCount} 条 / 本次将发 ${texts.length} 条`);

  const cfg = CFG[PLATFORM];
  if (!cfg) {
    console.error(`platforms.json 里没有 ${PLATFORM}`);
    process.exit(2);
  }

  // 小红书这类站点，评论框被「说点什么...」占位层盖住，必须先把占位层点开才能输入
  if (cfg.mountClick) {
    const ph = page.getByText(cfg.mountClick, { exact: false }).first();
    const ok = await ph.click({ timeout: 5000 }).then(() => true).catch(() => false);
    console.log(ok ? `点开了输入框（${cfg.mountClick}）` : `没找到「${cfg.mountClick}」，直接找输入框`);
    if (ok) await sleep(600);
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
  const stopFile = path.join(ROOT, "out", "os-stop.txt");
  for (let i = 0; i < texts.length; i++) {
    if (fs.existsSync(stopFile)) { console.log(`发现停止文件，退出（已发 ${i} 条）`); break; }
    const t = texts[i];
    // 节奏：成簇（连发 3–6 条、簇间停 30–90 秒），没有簇就退回指数分布
    let wait;
    if (i === 0) {
      wait = 0;
    } else if (BURST) {
      if (burstLeft <= 0) {
        burstLeft = Math.round(rand(BURST_MIN, BURST_MAX));
        wait = rand(IDLE_MIN, IDLE_MAX) * 1000;
        if (Math.random() < LONGCHANCE) wait += rand(60000, 240000);
      } else {
        wait = rand(GAP_MIN, GAP_MAX) * 1000;
      }
      burstLeft -= 1;
    } else {
      wait = Math.random() < LONGCHANCE ? LONGSEC * 1000 : expDelay(MEAN);
    }
    if (MODE === "dry") {
      console.log(`[${i + 1}/${texts.length}] 等 ${Math.round(wait / 1000)}s → ${t}`);
      continue;    }
    if (wait) await sleep(wait);
    // 多进程并发时，后台标签页会被浏览器节流，元素“不可交互”导致点击超时；先切到前台
    await page.bringToFront().catch(() => {});
    if (i === 0) console.log("前台化：ok");
    // 点输入框的随机位置，不总是正中。提交后页面会重渲染，旧句柄会失效
    // （boundingBox() 返回 null，再取 .x 就崩），所以每轮都重新定位一次。
    await box.el.scrollIntoViewIfNeeded().catch(() => {});
    let rect = await box.el.boundingBox().catch(() => null);
    if (!rect) {
      const again = await firstMatching(page, cfg.commentBox);
      if (again) {
        box = again;
        rect = await again.el.boundingBox().catch(() => null);
      }
    }
    if (!rect) {
      // 提交后评论面板会整块重渲染，输入框可能暂时不在；重挂一次再试，别整轮报废
      console.log(`[${i + 1}/${texts.length}] 输入框丢失，尝试重新挂载`);
      await mountCommentBox(page).catch(() => {});
      const again = await firstMatching(page, cfg.commentBox);
      if (again) {
        box = again;
        rect = await again.el.boundingBox().catch(() => null);
      }
    }
    if (!rect) {
      // 评论面板可能被折叠了：重新点开占位层再定位一次
      console.error(`[${i + 1}/${texts.length}] 输入框不可定位，尝试重新挂载`);
      if (cfg.mountClick) {
        await page.getByText(cfg.mountClick, { exact: false }).first().click({ timeout: 5000 }).catch(() => {});
        await sleep(1200);
      }
      const retryBox = await firstMatching(page, cfg.commentBox);
      if (retryBox) {
        box = retryBox;
        rect = await retryBox.el.boundingBox().catch(() => null);
      }
      if (!rect) {
        // 发多了以后面板可能彻底折叠，连占位层都点不出来——整页重载后再挂一次
        console.log(`[${i + 1}/${texts.length}] 重载页面后重试`);
        await page.goto(URL_, { waitUntil: "domcontentloaded" }).catch(() => {});
        await sleep(6000);
        await mountCommentBox(page).catch(() => {});
        const reloadBox = await firstMatching(page, cfg.commentBox);
        if (reloadBox) {
          box = reloadBox;
          rect = await reloadBox.el.boundingBox().catch(() => null);
        }
      }
      if (!rect) {
        console.error(`[${i + 1}/${texts.length}] 重载后仍不可定位，停下`);
        break;
      }
    }
    await page.mouse.move(rand(200, 1100), rand(200, 700), { steps: 8 });
    await page.mouse.click(rect.x + rand(10, rect.width - 10), rect.y + rand(4, rect.height - 4));
    // 上一轮失败时可能残留文字，先清空再输入，否则会和新内容叠在一起
    await page.keyboard.press("Control+A");
    await page.keyboard.press("Delete");
    await sleep(150);
    // 真人是一点点敲出来的：按字数给延迟（上限 6 秒），再叠一点随机
    const typeMs = Math.min(6000, t.length * rand(90, 160));
    await sleep(typeMs);
    // insertText 是 CDP 的整段插入：浏览器只看到“整句话突然出现”，没有任何按键事件。
    // keys 模式逐键敲，会产生真实的 keydown/keypress/keyup 序列（代价是慢一些）。
    if (TYPE_MODE === "keys") {
      await page.keyboard.type(t, { delay: rand(45, 120) });
    } else {
      // 提交前先滚两下评论，模拟“看几条再说话”
    if (arg("--pre-scroll", "off") !== "off") {
      // wheel 只对鼠标下方的可滚动区域生效：先把指针挪到页面中部，
      // 否则停在输入框上滚不动（之前就是这么“静默不滚”的）。
      const before = await page.evaluate(() => Math.round(window.scrollY));
      await page.mouse.move(rand(500, 800), rand(300, 500));
      for (let s = 0; s < 2; s++) {
        await page.mouse.wheel(0, rand(180, 520));
        await sleep(rand(600, 1600));
      }
      const after = await page.evaluate(() => Math.round(window.scrollY));
      if (i === 0) console.log(`预滚动：${before} → ${after}`);
    }
    // 逐字输入：一次性 insertText 是零延迟的，逐字带抖动更像手打
    const typeOnce = async () => {
      if (arg("--type-delay", "on") !== "off") {
        for (const ch of t) await page.keyboard.type(ch, { delay: rand(45, 180) });
      } else {
        await page.keyboard.insertText(t);
      }
    };
    await typeOnce();
    // 关键校验：字没进到编辑框就绝不算“已提交”——之前空输入框被当成成功，
    // 一连 15 条全丢，日志还全是“已提交”。
    let typed = (await editorText()).trim();
    if (!typed) {
      await box.el.click().catch(() => {});
      await sleep(300);
      await typeOnce();
      typed = (await editorText()).trim();
    }
    if (!typed) {
      console.error(`[${i + 1}/${texts.length}] 文字没进编辑框，停下（这条不算已发）`);
      break;
    }
    }
    await sleep(rand(300, 900));

    const editorSel = PLATFORM === "xhs" ? ".content-input" : ".public-DraftEditor-content";
    const editorText = () => page.$eval(editorSel, (el) => el.innerText).catch(() => "");
    const countNow = async () => {
      if (!cfg.countEl) return null;
      const raw = await page.$eval(cfg.countEl[0], (el) => el.innerText || "").catch(() => "");
      const m = String(raw).match(/(\d+)/);
      return m ? Number(m[1]) : null;
    };
    const beforeCount = await countNow();
    fs.appendFileSync(path.join(ROOT, "out", `pending-${postId}.txt`), JSON.stringify(t) + "\n");

    // 抖音：Enter 提交；小红书：Enter 不提交，必须点「发送」按钮
    if (PLATFORM === "xhs") {
      const btn = await firstMatching(page, cfg.submitButton);
      if (btn) await btn.el.click().catch(() => {});
      else await page.keyboard.press("Enter");
    } else {
      await page.keyboard.press("Enter");
    }

    // Enter 有时只是换行（图文页尤其）：1.2 秒没清空就点发送按钮
    await sleep(1200);
    if ((await editorText()).trim()) {
      // 合成 click 抖音不收，用真实鼠标点发送按钮中心
      const btnRect = await page
        .evaluate(() => {
          const cands = [...document.querySelectorAll("[class*='commentInput-right-ct']")]
            .map((e) => {
              const r = e.getBoundingClientRect();
              return { x: r.x + r.width / 2, y: r.y + r.height / 2, area: Math.round(r.width) * Math.round(r.height) };
            })
            .filter((x) => x.area > 100)
            .sort((a, b) => a.area - b.area);
          return cands.length ? { x: Math.round(cands[0].x), y: Math.round(cands[0].y) } : null;
        })
        .catch(() => null);
      if (btnRect) {
        await page.mouse.click(btnRect.x, btnRect.y);
        console.log("Enter 未提交，鼠标点了发送按钮");
      }
      await sleep(600);
    }

    const pollStart = Date.now();
    let cleared = !(await editorText()).trim();
    let grew = false;
    while (Date.now() - pollStart < SUBMIT_WAIT_SEC * 1000) {
      await sleep(400);
      cleared = !(await editorText()).trim();
      if (beforeCount !== null) {
        const c = await countNow();
        grew = c !== null && c > beforeCount;
        if (grew) break;
      }
      if (cleared) break;
    }
    const waitedSec = ((Date.now() - pollStart) / 1000).toFixed(1);

    if (!cleared) {
      const shot = path.join(ROOT, "out", `after-submit-${Date.now()}.png`);
      await page.screenshot({ path: shot, fullPage: false });
      // 检测是不是弹了人机验证：那种情况下必须把页面留给用户填验证码，不能关掉
      // 只看“可见”的验证框：登录面板里本来就有这些词，扫全页文本会误判
      // 精确判据：页面上出现**可见的**验证码输入框才算弹验证。
      // 扫文本会命中整个 body（页面里到处都有“验证”二字），之前就是这么误判的。
      const needVerify = await page
        .evaluate(() =>
          [...document.querySelectorAll("input")].some((i) => {
            const r = i.getBoundingClientRect();
            return r.width > 40 && r.height > 18 && /验证码/.test(i.getAttribute("placeholder") || "");
          })
        )
        .catch(() => false);
      // 提交被拦后页面必须留着：用户要在这里扫码/手动发一条来恢复，
      // 关掉页面等于把唯一的操作入口也关掉。
      if (true) {
        keepOpen = true;
        console.error(`[${i + 1}/${texts.length}] 需要短信验证：页面已保留，请在浏览器窗口里完成验证后重跑`);
      } else {
        console.error(`[${i + 1}/${texts.length}] 提交未确认（编辑器 ${SUBMIT_WAIT_SEC} 秒未清空），截图 ${shot}`);
      }
      console.error(`文本：${t}`);
      break;
    }
    fs.appendFileSync(sentFile, JSON.stringify(t) + "\n");
    if (OBSERVER_CDP && OBS_EVERY > 0 && (i + 1) % OBS_EVERY === 0) {
      console.log(`[observer] 第 ${i + 1} 条后: ${observerCount()} 条`);
    }
    console.log(`[${i + 1}/${texts.length}] 已提交（等待 ${waitedSec}s）：${t}`);
    await sleep(1200);

    // 每 STALL_CHECK 条抽查一次外部计数：如果连续两次不涨，说明评论被静默丢弃，
    // 继续发只是浪费文本和时间。停下并提示用户扫码验证（验证后计数会恢复）。
    if (STALL_SEC > 0 && Date.now() - lastCheckAt >= STALL_SEC * 1000) {
      lastCheckAt = Date.now();
      const now = await readCommentCount(ctx, URL_).catch(() => null);
      if (now !== null) {
        console.log(`  抽查计数：${now}（上次 ${lastCount === null ? "-" : lastCount}）`);
        if (lastCount !== null && now <= lastCount) {
          stallHits += 1;
          if (stallHits >= STALL_MISSES) {
            keepOpen = true;
            console.error(`【停滞】连续两次计数没涨（${lastCount} → ${now}），评论很可能被丢弃。`);
            console.error(`请在浏览器里完成扫码/短信验证后重新运行；已发 ${i + 1} 条。`);
            break;
          }
        } else {
          stallHits = 0;
        }
        lastCount = now;
      }
    }
  }

  if (!keepOpen) await page.close();
  await browser.close();
})().catch((e) => {
  console.error("出错：", e.message);
  process.exit(1);
});
