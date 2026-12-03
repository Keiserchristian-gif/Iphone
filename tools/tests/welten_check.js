// Bilder aus jeder der vier Welten: Eingang, ein großer Raum, Bossraum. Prüft auch, dass jede Requisite ein Bild hat.
// Je Welt: Ebene 1 mit Treppenraum, Ebene 3 mit Bossraum.
// node welten_check.js [ausgabe-ordner]
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype'), FILE = ROOT + '/spieltest.html', OUT = process.argv[2] || __dirname;
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{margin:0}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(FILE, 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = []; let bad = 0;
  const p = await b.newPage({ viewport: process.env.QUER ? { width: 1280, height: 760 } : { width: 390, height: 760 }, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  for (const [lv, tag] of [[0, 'kathedrale'], [10, 'gruft'], [20, 'hain'], [29, 'schlund']]) {
    const info = await p.evaluate(lv => { const r = window.__rm; r.prog.max = 37; r.chooseCls('ritter'); while (r.H.lv < 20) r.gainXp(5000); r.enterLevel(lv); r.H.inv = 1e9; for (const e of r.enemies) { e.sp = 0; e.dmg = 0; }
      const L = r.LV, ohne = [...new Set(L.props.map(o => o.n))].filter(n => !r.PDEF[n]); return { th: L.th.n, n: L.def.n, rooms: L.rooms.length, props: L.props.length, ohne }; }, lv);
    console.log(tag, JSON.stringify(info)); if (info.ohne.length) bad++;
    await p.waitForTimeout(1500);
    const big = await p.evaluate(() => { const r = window.__rm, L = r.LV; const R = L.rooms.filter(R => R.type === 'pack').sort((a, b) => b.w * b.h - a.w * a.h)[0] || L.rooms[1]; r.H.x = R.cx; r.H.y = R.cy + 60; return R.type; });
    await p.waitForTimeout(1200); await p.screenshot({ path: OUT + '/w_' + tag + '_raum.png' });
    await p.evaluate(() => { const r = window.__rm, L = r.LV, R = L.rooms.find(R => R.type === 'stairs'); r.H.x = R.cx; r.H.y = R.cy + 150; });
    await p.waitForTimeout(1200); await p.screenshot({ path: OUT + '/w_' + tag + '_treppe.png' });
    await p.evaluate(lv => { const r = window.__rm; r.enterLevel(lv, 2); r.H.inv = 1e9; for (const e of r.enemies) { e.sp = 0; e.dmg = 0; } const L = r.LV, R = L.rooms.find(R => R.type === 'boss'); r.H.x = R.cx; r.H.y = R.cy + 120; }, lv);
    await p.waitForTimeout(1200); await p.screenshot({ path: OUT + '/w_' + tag + '_boss.png' });
  }
  console.log('errors', errs.slice(0, 3), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
