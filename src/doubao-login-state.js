#!/usr/bin/env node
// Doubao login state via CDP 9333: prints LOGGED_IN / NOT_LOGGED_IN / ERROR
const { chromium } = require("playwright-core");

(async () => {
  const b = await chromium.connectOverCDP("http://127.0.0.1:9333");
  const pages = b.contexts()[0].pages();
  let logged = false;
  for (const p of pages) {
    try {
      const t = await p.evaluate(() => (document.body ? document.body.innerText.slice(0, 3000) : ""));
      if (t && !t.includes("\u767B\u5F55")) logged = true;
    } catch (_) {}
  }
  console.log(logged ? "LOGGED_IN" : "NOT_LOGGED_IN");
  await b.close().catch(() => {});
})().catch((e) => {
  console.error("ERROR " + String(e.message).split("\n")[0]);
  process.exit(1);
});
