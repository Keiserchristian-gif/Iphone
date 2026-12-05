const { chromium, devices } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.webmanifest': 'application/manifest+json' };
const srv = http.createServer((q, r) => { let u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') u = '/index.html'; const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = [];
  const ctx = await b.newContext({ ...devices['iPhone 14 Pro'] }); const p = await ctx.newPage();
  p.on('console', m => m.type() === 'error' && errs.push(m.text())); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/');
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.screenshot({ path: __dirname + '/web_intro.png' });
  console.log('title', await p.title(), '| hint', await p.evaluate(() => (document.getElementById('a2hs') || {}).textContent));
  console.log('manifest', await p.evaluate(() => fetch('manifest.webmanifest').then(r => r.json()).then(j => j.name + ' ' + j.display + ' icons ' + j.icons.length)));
  await p.waitForTimeout(1500);
  console.log('sw', await p.evaluate(() => navigator.serviceWorker.getRegistration().then(r => r ? (r.active ? 'aktiv' : 'wartet') : 'keiner')));
  await p.tap('#start'); await p.waitForTimeout(400); await p.tap('.clsc[data-c="jaeger"]'); await p.tap('#selGo'); await p.waitForTimeout(600); await p.evaluate(() => { if (document.getElementById('levels').hidden) window.__rm.showLevels(); }); await p.tap('#wmGo'); await p.waitForTimeout(2500);
  await p.screenshot({ path: __dirname + '/web_play.png' });
  console.log('läuft', await p.evaluate(() => ({ foes: window.__rm.enemies.length, snd: Object.keys(window.__rm.SND).length, dpr: devicePixelRatio, cached: 0 })));
  console.log('cache', await p.evaluate(() => caches.keys().then(ks => Promise.all(ks.map(k => caches.open(k).then(c => c.keys()).then(x => k + ':' + x.length))))));
  // zweiter Aufruf ohne Netz: kommt das Spiel aus dem Speicher?
  await p.waitForTimeout(16000); console.log('cache nach Vorladen', await p.evaluate(() => caches.keys().then(ks => Promise.all(ks.map(k => caches.open(k).then(c => c.keys()).then(x => k + ':' + x.length))))));
  await ctx.setOffline(true); await p.reload().catch(e => console.log('reload', e.message));
  console.log('offline start', await p.waitForFunction(() => document.getElementById('start') && !document.getElementById('start').disabled, null, { timeout: 15000 }).then(() => 'ok').catch(() => 'FEHLER'));
  console.log('errors', errs.slice(0, 5)); await b.close(); srv.close();
})();
