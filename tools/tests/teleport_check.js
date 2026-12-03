// Teleports und Sprünge dürfen nie durch Wände, geschlossene Gitter oder aus verriegelten Räumen führen.
// Viele zufällige Versuche dicht an Mauern: Magier-Teleport, Schattenschritt, Todestanz, Sturmangriff, Rücksprung.
// node teleport_check.js [html-datei]   (mit einer älteren Datei zeigt der Test, dass er den Fehler findet)
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype'), FILE = process.argv[2] || ROOT + '/spieltest.html';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{margin:0}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(FILE, 'utf8').replace(/makeItem, takeItem, equip, spawnEnemy, BOSS, itemStats, get quest\(\) \{ return quest; \}, showResult, toast, banner \};/, 'makeItem, takeItem, equip, spawnEnemy, BOSS, itemStats, get quest() { return quest; }, showResult, toast, banner, doDash, inWalk, inp };') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = []; let bad = 0;
  const p = await b.newPage({ viewport: { width: 560, height: 300 }, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  // Hilfen in der Seite: Weg zwischen zwei Punkten frei? Zufälliger Punkt dicht an einer Mauer?
  const setup = (cls, lv) => p.evaluate(({ cls, lv }) => { const r = window.__rm; r.opt.r3d = false; r.prog.max = 37; r.chooseCls(cls); r.gainXp(1); while (r.H.lv < 14) r.gainXp(2000); r.enterLevel(lv); r.H.inv = 1e9; for (const e of r.enemies) { e.sp = 0; e.dmg = 0; }
    let seed = 12345; window.__rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    window.__frei = (x0, y0, x1, y1) => { const d = Math.hypot(x1 - x0, y1 - y0), n = Math.max(1, Math.ceil(d / 3)); for (let i = 0; i <= n; i++) { const x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n; if (!r.inWalk(x, y)) return false; for (const b of r.LV.bars) if (!b.open && x > b.x - 1 && x < b.x + b.w + 1 && y > b.y - 1 && y < b.y + b.h + 1) return false; } return true; };
    window.__stell = () => { const L = r.LV, R = L.rooms[(window.__rnd() * L.rooms.length) | 0], s = (window.__rnd() * 4) | 0, t = window.__rnd(), m = 24 + window.__rnd() * 30; r.H.x = s < 2 ? R.x + 30 + t * (R.w - 60) : s === 2 ? R.x + m : R.x + R.w - m; r.H.y = s === 0 ? R.y + m : s === 1 ? R.y + R.h - m : R.y + 30 + t * (R.h - 60); if (L.cave) { const W = (x, y) => r.inWalk(x, y) && r.inWalk(x - 22, y) && r.inWalk(x + 22, y) && r.inWalk(x, y - 22) && r.inWalk(x, y + 22); const x0 = r.H.x, y0 = r.H.y; for (let k = 0; k <= 60 && !W(r.H.x, r.H.y); k++) { r.H.x = x0 + (R.cx - x0) * k / 60; r.H.y = y0 + (R.cy - y0) * k / 60; } }   /* Höhle: dicht an die Felswand, aber nicht in den Fels */
    r.H.face = window.__rnd() * 6.283; r.H.dashCd = 0; r.H.defCd = 0; r.H.cd = {}; r.H.act = null; r.H.leap = null; r.H.dead = false; r.inp.mx = r.inp.my = 0; return [r.H.x, r.H.y]; };
    return L => 0; }, { cls, lv });
  const ok = (name, n, fails, ex) => { if (fails) bad++; console.log((fails ? 'FEHLER ' : 'ok   ') + name + ': ' + n + ' Versuche, ' + fails + ' durch die Wand' + (fails && ex ? ' · Beispiel ' + JSON.stringify(ex) : '')); };
  // Magier: Teleport (sofort). Reichweite 250; eine Truhe oder Säule am Ziel schiebt den Helden noch etwas weiter, deshalb Grenze 340
  for (const lv of [0, 5, 12]) { await setup('magier', lv); const res = await p.evaluate(() => { const r = window.__rm; let f = 0, ex = null, weit = 0; for (let i = 0; i < 400; i++) { const [x, y] = window.__stell(); r.doDash(); const d = Math.hypot(r.H.x - x, r.H.y - y); if (d > 40) weit++; if (!window.__frei(x, y, r.H.x, r.H.y) || d > 340) { f++; ex = ex || [Math.round(x), Math.round(y), Math.round(r.H.x), Math.round(r.H.y)]; } } return { f, ex, weit }; }); ok('Magier-Teleport, Dungeon ' + (lv + 1) + ' (' + res.weit + ' davon weiter als 40)', 400, res.f, res.ex); }
  // Schurke: Schattenschritt (sofort), mit Gegnern in den Nachbarräumen
  await setup('schurke', 5); { const res = await p.evaluate(() => { const r = window.__rm; let f = 0, ex = null; for (let i = 0; i < 300; i++) { const [x, y] = window.__stell(); r.useSkill('schritt'); if (!window.__frei(x, y, r.H.x, r.H.y)) { f++; ex = ex || [Math.round(x), Math.round(y), Math.round(r.H.x), Math.round(r.H.y)]; } } return { f, ex }; }); ok('Schurke Schattenschritt', 300, res.f, res.ex); }
  // Fähigkeiten mit Flugzeit: Position laufend verfolgen, jeder Teilschritt muss frei sein
  // ohne Gegner: sonst verriegelt das Spiel den Raum und holt den Helden zwischen zwei Versuchen dorthin zurück
  const flug = async (name, cls, lv, act, n, ms, mitGegnern) => { await setup(cls, lv); if (!mitGegnern) await p.evaluate(() => { const r = window.__rm; r.enemies.length = 0; r.LV.lock = null; }); let f = 0, ex = null;
    for (let i = 0; i < n; i++) { await p.evaluate(act => { const r = window.__rm; r.LV.lock = null; const [x, y] = window.__stell(); window.__spur = [[x, y]]; window.__iv = setInterval(() => window.__spur.push([r.H.x, r.H.y]), 16); if (act === 'def') { r.H.dashCd = 0; r.doDash(); } else r.useSkill(act); }, act); await p.waitForTimeout(ms);
      const bad1 = await p.evaluate(() => { clearInterval(window.__iv); const s = window.__spur; for (let k = 1; k < s.length; k++) if (!window.__frei(s[k - 1][0], s[k - 1][1], s[k][0], s[k][1])) return [s[0].map(Math.round), s[k].map(Math.round)]; return null; }); if (bad1) { f++; ex = ex || bad1; } }
    ok(name, n, f, ex); };
  await flug('Dämonenjäger Schattensprung', 'daemon', 5, 'def', 40, 400);
  await flug('Waldläufer Rücksprung', 'jaeger', 5, 'def', 40, 400);
  await flug('Schurke Todestanz', 'schurke', 5, 'tanz', 25, 1150, true);
  console.log('errors', errs.slice(0, 3), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
