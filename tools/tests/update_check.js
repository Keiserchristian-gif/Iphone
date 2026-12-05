// stellt ein Update nach: erst alter Stand mit altem Service Worker, dann neuer Stand auf demselben Server
const { chromium, devices } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
let ROOT = process.argv[2]; const NEW = process.argv[3], failFirst = process.argv[4] === 'fail'; const seen = {};
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.json': 'application/json', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.webmanifest': 'application/manifest+json' };
let phase = 0;
const srv = http.createServer((q, r) => { let u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') u = '/index.html'; const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); }
  if (failFirst && phase === 1 && /\.(webp|jpg)$/.test(u) && !seen[q.url]) { seen[q.url] = 1; r.writeHead(503); return r.end(); }
  r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream', 'cache-control': 'public, max-age=0, must-revalidate' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = [];
  const ctx = await b.newContext({ ...devices['iPhone 14 Pro'] }); let p = await ctx.newPage();
  p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  const state = () => p.evaluate(() => { const r = window.__rm; return { cls: !!(window.LAY && window.LAY.cls), bow: !!(window.LAY && window.LAY.w.w_bow0), sw: navigator.serviceWorker.controller ? navigator.serviceWorker.controller.scriptURL.split('/').pop() : null }; });
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.waitForTimeout(14000);
  console.log('alt:', JSON.stringify(await state()), 'caches', await p.evaluate(() => caches.keys().then(ks => Promise.all(ks.map(k => caches.open(k).then(c => c.keys()).then(x => k + ':' + x.length))))));
  await p.close(); ROOT = NEW; phase = 1;
  for (let run = 1; run <= 3; run++) {
    p = await ctx.newPage(); p.on('pageerror', e => errs.push('PAGEERR ' + e.message)); const bad = []; p.on('requestfailed', q => bad.push(q.url().split('/').pop())); p.on('response', q => { if (q.status() >= 400) bad.push(q.status() + ' ' + q.url().split('/').pop()); });
    await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled, null, { timeout: 60000 });
    await p.tap('#start'); await p.waitForTimeout(500);
    const sel = await p.evaluate(() => !!document.querySelector('.clsc[data-c="magier"]')); if (sel) { await p.tap('.clsc[data-c="magier"]'); if (await p.$('#selGo')) await p.tap('#selGo'); await p.waitForTimeout(600); }
    await p.tap('#wmGo'); await p.waitForTimeout(4000);
    await p.screenshot({ path: __dirname + '/upd_' + run + '.png' });
    console.log('neu, Start ' + run + ':', JSON.stringify(await state()), 'Fehlversuche', bad.length, bad.slice(0, 4), await p.evaluate(() => JSON.stringify({ stand: (document.documentElement.outerHTML.match(/Stand ([0-9a-f]+)/) || [])[1] })));
    console.log('  caches', await p.evaluate(() => caches.keys().then(ks => Promise.all(ks.map(k => caches.open(k).then(c => c.keys()).then(x => k + ':' + x.length))))));
    console.log('  sw', await p.evaluate(() => navigator.serviceWorker.getRegistration().then(r => JSON.stringify({ active: r.active && r.active.state, waiting: !!r.waiting, installing: !!r.installing })))); await p.waitForTimeout(3000); await p.close(); await new Promise(r => setTimeout(r, 6000));
  }
  console.log('errors', errs.slice(0, 5)); await b.close(); srv.close();
})();
