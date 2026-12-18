// Temporary probe: 小红书网页版 互动按钮（点赞/收藏/关注） DOM 探测。只读，不点击。
const { chromium } = require('playwright-core');

(async () => {
  const browser = await chromium.connectOverCDP('http://127.0.0.1:9333');
  const ctx = browser.contexts()[0];
  console.log('contexts', browser.contexts().length, 'pages', ctx.pages().length);
  const page = ctx.pages().find(p => p.url().includes('about:blank')) || ctx.pages()[0] || await ctx.newPage();
  await page.goto('https://www.xiaohongshu.com/explore', { waitUntil: 'domcontentloaded', timeout: 60000 }).catch(e => console.log('goto err', e.message));
  await page.waitForTimeout(4000);
  console.log('url:', page.url());
  console.log('title:', await page.title());
  const text = await page.evaluate(() => document.body.innerText.slice(0, 600));
  console.log('text:', JSON.stringify(text));
  await page.screenshot({ path: 'out/probe-explore.png' });
  // find note links
  const links = await page.evaluate(() => Array.from(document.querySelectorAll('a[href*="/explore/"]')).slice(0, 5).map(a => a.href));
  console.log('note links:', links);
  global.__page = page;
  await browser.close().catch(() => {});
})().catch(e => { console.error('FATAL', e); process.exit(1); });