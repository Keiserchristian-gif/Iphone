const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('pageerror', e => errs.push('PAGEERR ' + e.message + (e.stack || '').split('\n').slice(0, 3).join(' ')));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(400);
  await p.evaluate(() => { const r = window.__rm; r.chooseCls('jaeger'); r.prog.max = 38; r.enterLevel(1); for (const e of r.enemies) if (e.kind !== 'dieb') { e.x += 6000; e.hx += 6000; } else e.dead = true; const R = r.LV.rooms[1]; r.H.x = R.cx; r.H.y = R.cy + 100; const t = r.spawnEnemy('dieb', R.cx, R.cy - 80, 5, false); t.room = null; t.g = null; t.label = 'Beutedieb'; window.__d = t; r.H.inv = 9999; });
  const pos = () => p.evaluate(() => { const t = window.__d, H = window.__rm.H; return { d: Math.round(Math.hypot(t.x - H.x, t.y - H.y)), aggro: t.aggro, dead: t.dead, fl: +(t.fl || 0).toFixed(1), gold: window.__rm.loot.filter(l => l.t === 'gold').length }; });
  for (let k = 0; k < 4; k++) { await p.waitForTimeout(1500); console.log(JSON.stringify(await pos())); if (k === 1) await p.screenshot({ path: __dirname + '/dieb.png' }); }
  await p.evaluate(() => { const r = window.__rm, t = window.__d; r.H.x = t.x - 60; r.H.y = t.y; t.hp = 1; r.H.face = 0; r.H.atkT = 0; document.getElementById('bAtk').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, pointerId: 5 })); });
  await p.waitForTimeout(1200); console.log('gefasst:', JSON.stringify(await pos()), 'Beute', await p.evaluate(() => window.__rm.loot.filter(l => l.t === 'item').length + window.__rm.H.bag.length));
  // zweiter Dieb entkommt
  await p.evaluate(() => { const r = window.__rm, R = r.LV.rooms[1]; const t = r.spawnEnemy('dieb', R.cx, R.cy, 5, false); t.room = null; t.label = 'Beutedieb'; t.aggro = true; t.fl = 13.5; window.__d = t; const n = r.LV.total; window.__n = n; });
  await p.waitForTimeout(2500); console.log('entkommen:', JSON.stringify(await pos()));
  console.log('errors', errs); await b.close(); srv.close();
})();
