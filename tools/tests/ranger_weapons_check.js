// Waldläufer: fünf Fernwaffen. Schaden je Sekunde ohne Fähigkeiten gegen eine Reihe Gegner, Durchschlag, Bild mit Armbrust in der Hand.
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype', OUT = process.argv[2] || __dirname;
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><style>body{margin:0}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.glb': 'model/gltf-binary' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
let bad = 0; const ok = (c, m) => { console.log((c ? 'ok   ' : 'FEHL ') + m); if (!c) bad++; };
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 700, height: 420 }, deviceScaleFactor: 2, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  const res = {};
  for (const ty of ['bow', 'lbow', 'rbow', 'xbow', 'hxbow']) {
    res[ty] = await p.evaluate(async ty => {
      const r = window.__rm, H = r.H; r.opt.diff = 0; r.prog.max = 99; r.chooseCls('jaeger'); while (H.lv < 14) r.gainXp(1e5);
      const w = r.makeItem(14, 0, 0, 'waffe'); w.r = 3; w.aff = []; w.type = ty; H.bag.push(w); r.equip(w); H.bag.length = 0;
      r.enterLevel(5); r.enemies.length = 0; r.LV.lock = null; { const R0 = r.LV.rooms[0]; H.x = R0.cx; H.y = R0.cy + 140; } H.inv = 1e9;   // Raummitte: in Höhlen ist der Rand unregelmäßig
      H.hp = H.maxHp; H.face = -Math.PI / 2;
      const es = []; for (let i = 0; i < 4; i++) { const e = r.spawnEnemy('skel', H.x, H.y - 150 - i * 34, 15, false); e.maxHp = e.hp = 1e9; e.dmg = 0; e.sp = 0; e.kb = 0; e.aggro = true; es.push(e); }
      const hp0 = es.map(e => e.hp), end = performance.now() + 10000;
      await new Promise(res => { const iv = setInterval(() => { r.inp.atk = true; for (const e of es) { e.x = H.x; e.y = H.y - 150 - es.indexOf(e) * 34; e.kx = e.ky = 0; } if (performance.now() > end) { clearInterval(iv); r.inp.atk = false; res(); } }, 30); });
      const d = es.map((e, i) => hp0[i] - e.hp);
      return { dps: Math.round(d[0] / 10), front: Math.round(d[0]), back: d.slice(1).map(Math.round), per: +(d[0] / 10 / H.dmg).toFixed(2), name: w.name };
    }, ty);
    console.log(ty, JSON.stringify(res[ty]));
  }
  ok((() => { const v = ['bow', 'lbow', 'rbow', 'xbow', 'hxbow'].map(k => res[k].dps), m = v.reduce((a, b) => a + b) / 5; return v.every(x => Math.abs(x / m - 1) < .3); })(), 'Alle Waffen ähnlich stark gegen einen Gegner (±30 % um den Schnitt, Zeitmessung schwankt)');
  ok(res.bow.back.every(v => v === 0) && res.lbow.back.every(v => v === 0), 'Bögen treffen nur den ersten Gegner');
  ok(res.xbow.back[0] > 0 && res.xbow.back[1] < res.xbow.back[0] * .15, 'Leichte Armbrust durchschlägt genau einen Gegner');
  ok(res.hxbow.back.every(v => v > 0), 'Schwere Armbrust durchschlägt die ganze Reihe');
  // Bild: Held mit Armbrust in der Hand, schießend
  for (const ty of ['xbow', 'hxbow', 'lbow']) {
    await p.evaluate(ty => { const r = window.__rm, H = r.H; const w = r.makeItem(22, 0, 0, 'waffe'); w.r = 4; w.type = ty; H.bag.push(w); r.equip(w); r.enemies.length = 0; const e = r.spawnEnemy('skel', H.x + 260, H.y + 40, 15, false); e.dmg = 0; e.maxHp = e.hp = 1e9; r.inp.atk = true; }, ty);
    await p.waitForTimeout(900); await p.screenshot({ path: OUT + '/rw_' + ty + '.png' });
    await p.evaluate(() => { window.__rm.inp.atk = false; });
  }
  ok(!errs.length, 'keine Fehler · ' + errs.slice(0, 3).join(' | '));
  await b.close(); srv.close(); console.log(bad ? bad + ' FEHLER' : 'alles ok'); process.exit(bad ? 1 : 0);
})();
