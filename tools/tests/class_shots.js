// Nahaufnahmen der Charaktere: Stand, Lauf, Angriff, je mit zwei Rüstungsstufen
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 3, hasTouch: true });
  p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(400);
  const clip = { x: 95, y: 230, width: 200, height: 200 };
  for (const c of (process.argv[2] || 'ritter,jaeger,magier,schurke').split(',')) {
    await p.evaluate(c => { const r = window.__rm; r.chooseCls(c); r.gainXp(1); while (r.H.lv < 10) r.gainXp(400); r.enterLevel(0); for (const e of r.enemies) { e.x += 3000; e.hx += 3000; } r.H.x = 0; r.H.y = 60; }, c);
    await p.waitForTimeout(2500);
    let n = 0; const shot = async tag => p.screenshot({ path: __dirname + '/sh_' + c + '_' + (n++) + '.png', clip });
    await p.evaluate(() => { window.__rm.H.face = Math.PI / 2 + .5; window.__rm.H.inv = 0; }); await p.waitForTimeout(300); await shot();
    await p.evaluate(() => { document.getElementById('bAtk').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, pointerId: 5 })); }); await p.waitForTimeout(160); await shot();
    await p.evaluate(() => { document.getElementById('bAtk').dispatchEvent(new PointerEvent('pointerup', { bubbles: true, pointerId: 5 })); });
    await p.waitForTimeout(500); await p.keyboard.down('KeyD'); await p.waitForTimeout(350); await shot(); await p.keyboard.up('KeyD'); await p.keyboard.down('KeyW'); await p.waitForTimeout(350); await shot(); await p.keyboard.up('KeyW');
    for (const rr of [2, 4]) { await p.evaluate(rr => { const r = window.__rm; for (const sl of ['ruestung', 'waffe']) { const it = r.makeItem(12, rr, 0, sl, 5); it.r = rr; r.H.bag.push(it); r.equip(it); } r.H.face = Math.PI / 2 - .6; }, rr); await p.waitForTimeout(1800); await shot(); }
  }
  console.log('errors', errs.slice(0, 5)); await b.close(); srv.close();
})();
