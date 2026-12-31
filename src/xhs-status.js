#!/usr/bin/env node
/**
 * 查看各 profile 的登录状态（靠 CDP 端口）。
 *   node src/xhs-status.js 9401 9402 9403
 * 没给参数就扫 9401..9408。
 */
const { chromium } = require("playwright-core");

const ports = process.argv.slice(2).map(Number).filter(Boolean);
const list = ports.length ? ports : [1, 2, 3, 4, 5, 6, 7, 8].map((n) => 9400 + n);

(async () => {
  for (const port of list) {
    try {
      const b = await chromium.connectOverCDP(`http://127.0.0.1:${port}`);
      const ctx = b.contexts()[0];
      const p = ctx.pages()[0] || (await ctx.newPage());
      await p.waitForTimeout(1500);
      const s = await p.evaluate(() => ({
        url: location.href.slice(0, 70),
        needLogin: /扫码登录|手机号登录|登录后/.test(document.body.innerText.slice(0, 600)),
        title: document.title.slice(0, 30),
      }));
      console.log(`port ${port}: ${s.needLogin ? "未登录" : "已登录"} | ${s.title} | ${s.url}`);
      await b.close();
    } catch (e) {
      console.log(`port ${port}: 未运行（${e.message.split("\n")[0]}）`);
    }
  }
})();
