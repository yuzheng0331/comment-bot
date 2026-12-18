const { chromium } = require('playwright-core');
(async () => {
  const browser = await chromium.connectOverCDP('http://127.0.0.1:9333');
  const ctx = browser.contexts()[0];
  const page = ctx.pages().find(p => p.url().includes('/user/profile/')) || ctx.pages()[0];
  await page.waitForTimeout(2000);
  const r = await page.evaluate(() => ({
    title: document.title,
    names: Array.from(document.querySelectorAll('[class*=user-name],[class*=userName],[class*=nickname],.name')).slice(0,5).map(e=>({cls:(e.className||'').toString().slice(0,50), t:(e.innerText||'').trim().slice(0,30)})),
    top: document.body.innerText.slice(0,200)
  }));
  console.log(JSON.stringify(r).slice(0,1200));
  await browser.close().catch(()=>{});
})().catch(e => { console.error('FATAL', e); process.exit(1); });