const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(500); await p.screenshot({ path: __dirname + '/m_cls.png' });
  await p.evaluate(() => { const r = window.__rm; r.chooseCls('magier'); r.prog.max = 9; r.gainXp(1); while (r.H.lv < 12) r.gainXp(900); r.gainXp(500); r.H.gold = 1840; for (const sl of ['waffe', 'ruestung', 'helm', 'ring']) { const it = r.makeItem(10, 2, 0, sl); r.H.bag.push(it); r.equip(it); } for (let k = 0; k < 9; k++) { const it = r.makeItem(9 + k, k % 5, 0, null, 5); it.r = k % 6; r.H.bag.push(it); } });
  await p.evaluate(() => { document.getElementById('levels').hidden = true; window.__rm.enterLevel(2); }); await p.waitForTimeout(1500);
  for (const t of ['dng', 'eq', 'held', 'opt']) { await p.evaluate(t => { window.__rm.closeInv(); window.__rm.openMenu(t); }, t); await p.waitForTimeout(500); if (t === 'eq') { await p.evaluate(() => { const b = document.querySelector('.bag .slot .up'); if (b) b.parentElement.click(); }); await p.waitForTimeout(400); await p.evaluate(() => document.getElementById('inv').scrollTo(0, 0)); await p.waitForTimeout(200); } await p.screenshot({ path: __dirname + '/m_' + t + '.png' }); if (t === 'eq') { await p.evaluate(() => document.getElementById('inv').scrollTo(0, 430)); await p.waitForTimeout(250); await p.screenshot({ path: __dirname + '/m_eq2.png' }); } }
  await p.evaluate(() => { window.__rm.closeInv(); document.getElementById('respawn'); }); 
  console.log('errors', errs); await b.close(); srv.close();
})();
