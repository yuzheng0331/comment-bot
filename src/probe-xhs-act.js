const { chromium } = require('playwright-core');
const sleep = ms => new Promise(r => setTimeout(r, ms));
(async () => {
  const browser = await chromium.connectOverCDP('http://127.0.0.1:9333');
  const ctx = browser.contexts()[0];
  const page = ctx.pages().find(p => p.url().includes('/explore/')) || ctx.pages()[0];
  console.log('page', page.url().slice(0,120));
  const snap = async (label) => {
    const s = await page.evaluate(() => {
      const q = (sel) => { const e = document.querySelector(sel); if (!e) return null; const svg = e.querySelector('svg use'); return { cls: (e.className||'').toString().slice(0,60), count: (e.querySelector('.count')?.innerText||e.innerText||'').trim().slice(0,20), href: svg ? svg.getAttribute('href') : null }; };
      const f = document.querySelector('.note-detail-follow-btn');
      return { like: q('.engage-bar .like-wrapper'), collect: q('.engage-bar .collect-wrapper'), chat: q('.engage-bar .chat-wrapper'), follow: f ? { text: f.innerText.trim().slice(0,10), cls: (f.className||'').toString().slice(0,60) } : null };
    });
    console.log(label, JSON.stringify(s));
    return s;
  };
  await snap('before');
  await page.locator('.engage-bar .like-wrapper').click({ timeout: 5000 }).catch(e => console.log('like click err', e.message.slice(0,120)));
  await sleep(1500); await snap('after-like');
  await page.locator('.engage-bar .collect-wrapper').click({ timeout: 5000 }).catch(e => console.log('collect click err', e.message.slice(0,120)));
  await sleep(1500); await snap('after-collect');
  const f = page.locator('.note-detail-follow-btn');
  if (await f.count()) { await f.first().click({ timeout: 5000 }).catch(e => console.log('follow click err', e.message.slice(0,120))); await sleep(1500); await snap('after-follow'); } else console.log('no follow btn');
  await sleep(15000);
  await snap('after-wait15s');
  const txt = await page.evaluate(() => document.body.innerText.slice(0, 300));
  console.log('body:', JSON.stringify(txt).slice(0, 400));
  await page.screenshot({ path: 'out/probe-after-actions.png' }).catch(()=>{});
  await browser.close().catch(()=>{});
})().catch(e => { console.error('FATAL', e); process.exit(1); });