const { chromium } = require('playwright-core');
(async () => {
  const browser = await chromium.connectOverCDP('http://127.0.0.1:9333');
  const ctx = browser.contexts()[0];
  const page = ctx.pages().find(p => p.url().includes('/explore/')) || ctx.pages()[0];
  await page.reload({ waitUntil: 'domcontentloaded' }).catch(()=>{});
  await page.waitForTimeout(4000);
  const st = await page.evaluate(() => {
    const q = (sel) => { const e = document.querySelector(sel); const u = e?.querySelector('svg use'); return { count: (e?.querySelector('.count')?.innerText||'').trim(), href: u?.getAttribute('href')||null }; };
    return { like: q('.engage-bar .like-wrapper'), collect: q('.engage-bar .collect-wrapper'), followed: document.body.innerText.includes('已关注') };
  });
  console.log('after reload:', JSON.stringify(st));
  await browser.close().catch(()=>{});
})().catch(e => { console.error('FATAL', e); process.exit(1); });