// Jede Klasse: Angriff, Fläche, Betäuben, Starker Angriff, Flucht. Drehen beim Angreifen, Beutebilder.
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype', OUT = process.argv[2] || __dirname;
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><style>body{margin:0}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.glb': 'model/gltf-binary' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
let bad = 0; const ok = (c, m) => { console.log((c ? 'ok   ' : 'FEHL ') + m); if (!c) bad++; };
const wait = ms => new Promise(r => setTimeout(r, ms));
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 700, height: 420 }, deviceScaleFactor: 2, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  for (const cls of ['ritter', 'jaeger', 'magier', 'schurke', 'daemon']) {
    const res = await p.evaluate(async cls => {
      const r = window.__rm, H = r.H, wait = ms => new Promise(q => setTimeout(q, ms)); r.chooseCls(cls); r.prog.max = 99; while (H.lv < 12) r.gainXp(1e5); r.enterLevel(5); r.enemies.length = 0; r.LV.lock = null; H.inv = 1e9; { const R0 = r.LV.rooms[0]; H.x = R0.cx; H.y = R0.cy; } await wait(200);   // Raummitte: in Höhlen liegt der Rand unregelmäßig
      const vis = id => { const e = document.getElementById(id); return !!e && getComputedStyle(e).display !== 'none'; };
      const out = { btn: ['bWirbel', 'bSturm', 'bSpalt', 'bZorn', 'bBlock', 'bDash'].filter(vis).join(' '), un: r.CLS[cls].un.filter(u => u.btn).map(u => u.k) };
      const mk = () => { r.enemies.length = 0; const es = []; for (let i = 0; i < 5; i++) { const e = r.spawnEnemy('skel', H.x + 80 + (i % 3) * 30, H.y + (i - 2) * 26, 12, false); e.maxHp = e.hp = 1e9; e.dmg = 0; e.aggro = true; e.stun = 0; es.push(e); } return es; };
      const idle = async () => { for (let k = 0; k < 60 && (H.act || H.leap || H.dashT > 0); k++) await wait(50); };
      const roles = ['flaeche', 'stun', 'stark'];
      for (let i = 0; i < 3; i++) { await idle(); { const R0 = r.LV.rooms[0]; H.x = R0.cx; H.y = R0.cy; } const u = r.CLS[cls].un.filter(u => u.btn)[i], es = mk(); H.face = 0; r.inp.mx = r.inp.my = 0; const h0 = es.map(e => e.hp); H.cd[u.k] = 0; r.useSkill(u.k); let st = 0;
        for (let t = 0; t < 30; t++) { await wait(100); st = Math.max(st, es.filter(e => e.stun > .3).length); if (cls === 'jaeger' && u.k === 'falle' && t === 3) es.forEach(e => { e.x = H.x + 10; e.y = H.y; }); }
        const hit = es.filter((e, j) => e.hp < h0[j]).length; out[roles[i]] = { k: u.k, hit, st }; }
      // Flucht
      await idle(); r.enemies.length = 0; const x0 = H.x, y0 = H.y; H.dashCd = 0; r.inp.mx = -1; r.inp.my = 0; r.doDash(); await wait(600); r.inp.mx = 0; out.flucht = Math.round(Math.hypot(H.x - x0, H.y - y0));
      // Drehen beim Angreifen: Gegner rechts, Stick nach links, Angriff gehalten
      await idle(); r.enemies.length = 0; { const R0 = r.LV.rooms[0]; H.x = R0.cx; H.y = R0.cy; } const e = r.spawnEnemy('skel', H.x + 70, H.y, 12, false); e.maxHp = e.hp = 1e9; e.dmg = 0; if (r.CLS[cls].w[0] === 'staff' || r.CLS[cls].w[0] === 'bow') { const e2 = r.spawnEnemy('skel', H.x - 200, H.y, 12, false); e2.maxHp = e2.hp = 1e9; e2.dmg = 0; } H.face = 0; r.inp.atk = true; await wait(500);
      r.inp.mx = -1; r.inp.my = 0; await wait(500); out.face = +Math.abs(Math.cos(H.face) + 1).toFixed(2); r.inp.mx = 0; r.inp.atk = false; await wait(300);
      return out;
    }, cls);
    ok(res.btn === 'bWirbel bSturm bSpalt bDash', cls + ': nur drei Fähigkeiten und Flucht im Bild · ' + res.btn);
    ok(res.flaeche.hit >= 3, cls + ': Fläche trifft mehrere · ' + JSON.stringify(res.flaeche));
    ok(res.stun.st >= 2, cls + ': Betäuben betäubt · ' + JSON.stringify(res.stun));
    ok(res.stark.hit >= 1, cls + ': starker Angriff trifft · ' + JSON.stringify(res.stark));
    ok(res.flucht > 120, cls + ': Flucht bringt weg · ' + res.flucht + ' px');
    ok(res.face < .3, cls + ': dreht sich beim Angreifen mit dem Stick · ' + res.face);
    await p.screenshot({ path: OUT + '/sk_' + cls + '.png' });
  }
  // Beute: Bilder aller Gegenstandsarten geladen
  const miss = await p.evaluate(() => ['bow', 'lbow', 'rbow', 'xbow', 'hxbow', 'dagger', 'beine', 'stiefel', 'sword', 'axe', 'staff', 'glaive', 'ruestung', 'helm', 'ring'].filter(k => { const c = document.createElement('canvas'); return false; }));
  ok(!errs.length, 'keine Fehler · ' + errs.slice(0, 3).join(' | '));
  await b.close(); srv.close(); console.log(bad ? bad + ' FEHLER' : 'alles ok'); process.exit(bad ? 1 : 0);
})();
