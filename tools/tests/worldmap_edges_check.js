const { chromium, devices } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = [];
  // Safari auf dem iPhone mit Adressleiste: nur etwa 660 Punkte Höhe sichtbar
  const p = await b.newPage({ viewport: { width: 390, height: 664 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(400);
  await p.evaluate(() => { const r = window.__rm; r.prog.max = 6; r.chooseCls('magier'); });
  await p.waitForTimeout(900);
  const vis = () => p.evaluate(() => { const top = document.getElementById('wmTop').getBoundingClientRect().bottom - 26, card = document.getElementById('wmCard').getBoundingClientRect().top, out = []; for (const n of document.querySelectorAll('.wn')) { const q = n.getBoundingClientRect(), cy = q.top + q.height / 2; if (cy > top && cy < card && q.left > -5 && q.right < innerWidth + 5) out.push(+n.dataset.i + 1); } return out.join(','); });
  console.log('sichtbar zu Beginn (Dungeon 7 gewählt):', await vis());
  for (const i of [0, 1, 2, 29, 37]) { await p.evaluate(i => document.querySelector('.wn[data-i="' + i + '"]').click(), i); await p.waitForTimeout(900); const q = await p.evaluate(i => { const n = document.querySelector('.wn[data-i="' + i + '"]').getBoundingClientRect(), top = document.getElementById('wmTop').getBoundingClientRect().bottom - 26, card = document.getElementById('wmCard').getBoundingClientRect().top; return { y: Math.round(n.top + n.height / 2), frei: [Math.round(top), Math.round(card)] }; }, i); console.log('Dungeon', i + 1, JSON.stringify(q), q.y > q.frei[0] && q.y < q.frei[1] ? 'sichtbar' : 'VERDECKT'); if (i === 0) await p.screenshot({ path: __dirname + '/wm2_1.png' }); }
  // ganz nach unten schieben: sind 1 bis 3 über der Karte?
  await p.evaluate(() => { const sc = document.getElementById('wmScroll'); sc.scrollTo(0, sc.scrollHeight); }); await p.waitForTimeout(400); console.log('ganz unten sichtbar:', await vis()); await p.screenshot({ path: __dirname + '/wm2_2.png' });
  console.log('errors', errs); await b.close(); srv.close();
})();
