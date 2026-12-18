const { chromium } = require('playwright-core');
(async () => {
  const browser = await chromium.connectOverCDP('http://127.0.0.1:9333');
  const ctx = browser.contexts()[0];
  const page = ctx.pages().find(p => p.url().includes('/explore/')) || ctx.pages()[0];
  const html = await page.evaluate(() => {
    const el = document.querySelector('.interactions.engage-bar');
    return el ? el.outerHTML.slice(0, 4000) : 'no engage-bar';
  });
  console.log(html);
  await browser.close().catch(()=>{});
})().catch(e => { console.error('FATAL', e); process.exit(1); });