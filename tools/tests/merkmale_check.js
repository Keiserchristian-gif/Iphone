// Eigenheiten der vier Welten: Beschwörungskreise, Sarkophage und Pfützen, aufbrechende Gräber und Irrlichter, Lava; dazu Champions und weniger Tränke.
// node merkmale_check.js
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype'), FILE = ROOT + '/spieltest.html';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{margin:0}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(FILE, 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = []; let bad = 0;
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  const fail = m => { bad++; console.log('FEHLER', m); };
  const wait = ms => p.waitForTimeout(ms);
  await p.evaluate(() => { const r = window.__rm; r.prog.max = 37; r.chooseCls('ritter'); while (r.H.lv < 25) r.gainXp(5000); });
  // Welt suchen, in der es das Merkmal gibt
  const finde = (from, to, test) => p.evaluate(([from, to, test]) => { const r = window.__rm, f = new Function('L', 'r', 'return ' + test); for (let i = from; i <= to; i++) for (let fl = 0; fl < 3; fl++) { r.enterLevel(i, fl); if (f(r.LV, r)) return [i, fl]; } return null; }, [from, to, test]);
  // Champions und Tränke
  const ch = await p.evaluate(() => { const r = window.__rm; let n = 0, c2 = 0; for (let i = 0; i < 38; i += 4) { r.enterLevel(i, 1); for (const e of r.enemies) if (e.elite && !e.mini) { n++; if (e.aff2) c2++; } } return { n, c2, pots: r.H.pots }; });
  console.log('Champions', JSON.stringify(ch)); if (!ch.n || ch.c2 !== ch.n) fail('Champions ohne zweite Eigenschaft'); if (ch.pots !== 2) fail('Tränke ' + ch.pots);
  // Kathedrale: Kreis ruft Verstärkung, erlischt mit dem Priester
  let w = await finde(0, 9, 'L.circles.length > 0');
  if (!w) fail('kein Beschwörungskreis'); else {
    const a = await p.evaluate(() => { const r = window.__rm, c = r.LV.circles[0]; r.H.inv = 1e9; r.H.x = c.R.cx; r.H.y = c.R.cy + 150; c.priest.aggro = true;   /* Held im Raum des Kreises, sonst verliert der Priester ihn aus den Augen */ c.t = 0; window.__c = c; return r.LV.total; });
    await wait(700); const b1 = await p.evaluate(() => ({ n: window.__c.n, total: window.__rm.LV.total }));
    if (b1.n < 1 || b1.total <= a) fail('Kreis ruft niemanden ' + JSON.stringify(b1));
    await p.evaluate(() => window.__rm.kill(window.__c.priest)); await wait(300);
    const off = await p.evaluate(() => window.__c.off && window.__c.p.n === 'fd_rune'); if (!off) fail('Kreis erlischt nicht');
    console.log('Kreis', JSON.stringify(w), 'gerufen', b1.n);
  }
  // Gruft: Sarkophag öffnet sich, Pfütze bremst
  w = await finde(10, 19, "L.props.some(o => o.sarc) && L.pools.length > 0");
  if (!w) fail('Gruft ohne Sarkophag oder Pfützen'); else {
    await p.evaluate(() => { const r = window.__rm, o = r.LV.props.find(o => o.sarc); r.H.inv = 1e9; window.__o = o; r.H.x = o.x; r.H.y = o.y + 40; }); await wait(300);
    const s = await p.evaluate(() => window.__o.n); if (s !== 'g_sarc_open') fail('Sarkophag bleibt zu');
    await p.evaluate(() => { const r = window.__rm, o = r.LV.pools[0]; r.H.x = o.x; r.H.y = o.y; r.H.slowT = 0; }); await wait(200);
    const sl = await p.evaluate(() => window.__rm.H.slowT > 0); if (!sl) fail('Pfütze bremst nicht'); console.log('Gruft', JSON.stringify(w), 'ok');
  }
  // Totenhain: Grab bricht auf, Irrlicht wandert und löst sich auf
  w = await finde(20, 28, "L.props.some(o => o.rise) && L.wisps.length > 0");
  if (!w) fail('Hain ohne Gräber oder Irrlicht'); else {
    const t0 = await p.evaluate(() => { const r = window.__rm, o = r.LV.props.find(o => o.rise); r.H.inv = 1e9; window.__o = o; const t = r.LV.total; r.H.x = o.x; r.H.y = o.y + 60; return t; }); await wait(300);
    const t1 = await p.evaluate(() => window.__rm.LV.total); if (t1 < t0 + 2) fail('Grab bricht nicht auf');
    for (let k = 0; k < 14; k++) { const fertig = await p.evaluate(() => { const r = window.__rm, q = r.LV.wisps[0]; r.H.x = q.x; r.H.y = q.y; return q.done; }); if (fertig) break; await wait(1500); }
    const wi = await p.evaluate(() => ({ hop: window.__rm.LV.wisps[0].hop, done: window.__rm.LV.wisps[0].done })); console.log('Hain', JSON.stringify(w), 'Irrlicht', JSON.stringify(wi)); if (!wi.done) fail('Irrlicht löst sich nicht auf');
  }
  // Schlund: Lava schadet dem Helden und verbrennt zurückgestoßene Gegner
  w = await finde(29, 37, 'L.pools.length > 0');
  if (!w) fail('Schlund ohne Lava'); else {
    const r1 = await p.evaluate(() => { const r = window.__rm; for (const q of r.enemies) { q.dmg = 0; q.sp = 0; } const o = r.LV.pools.sort((a, b) => b.k - a.k)[0], e = r.enemies.find(e => !e.dead && e.kind !== 'boss' && !e.K.fly && !e.elite); r.H.inv = 0; r.H.hp = r.H.maxHp; r.H.x = o.x; r.H.y = o.y; e.x = o.x - 25; e.y = o.y; e.kbT = 1e9; r.H.lastHurt = 1e9; e.stun = 5; window.__e = e; return { hp: r.H.hp, ehp: e.hp, emax: e.maxHp, T: r.T, pz: r.paused }; });
    await wait(1800); const r2 = await p.evaluate(() => ({ hp: window.__rm.H.hp, ehp: window.__e.hp, dead: window.__e.dead, lt: window.__rm.LV.lavaT, hd: window.__rm.H.dead, hx: window.__rm.H.x, dash: window.__rm.H.dashT, leap: !!window.__rm.H.leap, res: document.getElementById('result').hidden, dd: document.getElementById('dead').hidden, lv: document.getElementById('levels').hidden, pz: window.__rm.paused, T: window.__rm.T, hs: window.__rm.hitStop }));
    console.log('Schlund', JSON.stringify(w), JSON.stringify(r1), JSON.stringify(r2)); if (r2.hp >= r1.hp) fail('Lava schadet dem Helden nicht'); if (!r2.dead && r2.ehp > r1.ehp - r1.emax * .2) fail('Gegner verbrennt nicht');
  }
  console.log('errors', errs.slice(0, 3), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
