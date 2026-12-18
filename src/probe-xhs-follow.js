const { chromium } = require('playwright-core');
const sleep = ms => new Promise(r => setTimeout(r, ms));
(async () => {
  const browser = await chromium.connectOverCDP('http://127.0.0.1:9333');
  const ctx = browser.contexts()[0];
  const page = ctx.pages().find(p => p.url().includes('/explore/')) || ctx.pages()[0];
  const st = await page.evaluate(() => ({ hasFollowed: document.body.innerText.includes('已关注'), followHtml: (document.querySelector('.note-detail-follow-btn')?.outerHTML||'').slice(0,300), dialogs: Array.from(document.querySelectorAll('[class*=modal], [class*=dialog], [class*=verify], [class*=captcha]')).slice(0,5).map(e=>({cls:(e.className||'').toString().slice(0,60), t:(e.innerText||'').trim().slice(0,40)})) }));
  console.log(JSON.stringify(st).slice(0,800));
  const btn = page.locator('button.follow-button:visible');
  console.log('visible button count:', await btn.count());
  if (await btn.count()) { await btn.first().click({ timeout: 5000 }).then(()=>console.log('clicked button')).catch(e=>console.log('btn click err', e.message.slice(0,120))); await sleep(2500); }
  const st2 = await page.evaluate(() => ({ hasFollowed: document.body.innerText.includes('已关注'), followText: (document.querySelector('.note-detail-follow-btn')?.innerText||'').trim() }));
  console.log('after button click:', JSON.stringify(st2));
  await browser.close().catch(()=>{});
})().catch(e => { console.error('FATAL', e); process.exit(1); });