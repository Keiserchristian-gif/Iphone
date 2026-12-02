// Krieger: zwei Waffen im Bild, Blutrausch, Klingenwirbel, Schlachtruf (betäubt), Doppelhieb, Ausweichrolle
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
  const info = await p.evaluate(() => { const r = window.__rm, H = r.H; r.chooseCls('ritter'); r.prog.max = 99; while (H.lv < 12) r.gainXp(1e5); const w = r.makeItem(14, 0, 0, 'waffe'); w.r = 3; w.type = 'axe'; H.bag.push(w); r.equip(w); r.enterLevel(5); r.enemies.length = 0; r.LV.lock = null; return { n: r.CLS.ritter.n, trkl: !!window.TRKL && Object.keys(window.TRKL).length, def: r.CLS.ritter.escN, btns: r.CLS.ritter.un.filter(u => u.btn).length }; });
  ok(info.n === 'Krieger' && info.trkl >= 10 && info.def === 'Ausweichrolle' && info.btns === 3, 'Krieger mit Spur der linken Hand, drei Fähigkeiten und Ausweichrolle · ' + JSON.stringify(info));
  // Bilder: laufen, schlagen, wirbeln
  for (const [nm, f] of [['run', 'r.inp.mx = 1; r.inp.my = 0;'], ['atk', 'r.inp.mx = 0; r.inp.atk = true;'], ['idle', 'r.inp.atk = false;']]) {
    await p.evaluate(f => { const r = window.__rm; eval(f); }, f); await p.waitForTimeout(nm === 'atk' ? 250 : 700); await p.screenshot({ path: OUT + '/wr_' + nm + '.png' });
  }
  // Blutrausch und Doppelhieb, Schlachtruf
  const sk = await p.evaluate(async () => { const r = window.__rm, H = r.H; H.inv = 1e9; r.enemies.length = 0; const es = []; for (let i = 0; i < 3; i++) { const e = r.spawnEnemy('skel', H.x + 60 + i * 10, H.y + (i - 1) * 30, 12, false); e.maxHp = e.hp = 1e9; e.dmg = 0; e.aggro = true; es.push(e); }
    H.face = 0; r.inp.mx = r.inp.my = 0; r.inp.atk = true; await new Promise(res => setTimeout(res, 2500)); r.inp.atk = false; const rage = H.rageN;
    for (let k = 0; k < 40 && (H.act || H.leap || H.dashT > 0); k++) await new Promise(res => setTimeout(res, 50)); await new Promise(res => setTimeout(res, 300)); H.face = 0; es.forEach((e, i) => { e.x = H.x + 60; e.y = H.y + (i - 1) * 30; e.kx = e.ky = 0; e.stun = 1; }); const hp0 = es.map(e => e.hp); H.cd.doppel = 0; r.useSkill('doppel'); await new Promise(res => setTimeout(res, 600)); const dd = es.map((e, i) => hp0[i] - e.hp); 
    for (let k = 0; k < 40 && (H.act || H.leap || H.dashT > 0); k++) await new Promise(res => setTimeout(res, 50)); es.forEach(e => e.stun = 0); H.cd.ruf = 0; r.useSkill('ruf'); await new Promise(res => setTimeout(res, 300)); const stun = es.filter(e => e.stun > 0).length; return { rage, dd: dd.map(Math.round), stun, cry: H.cryT, hit: Math.round(H.dmg) }; });
  ok(sk.rage >= 3, 'Blutrausch baut sich auf · ' + sk.rage);
  ok(sk.dd.every(v => v > sk.hit * 3), 'Doppelhieb trifft alle vorn · ' + JSON.stringify(sk));
  ok(sk.cry > 7 && sk.stun >= 3, 'Schlachtruf betäubt alle und stärkt · ' + JSON.stringify(sk));
  await p.screenshot({ path: OUT + '/wr_ruf.png' });
  ok(!errs.length, 'keine Fehler · ' + errs.slice(0, 3).join(' | '));
  await b.close(); srv.close(); console.log(bad ? bad + ' FEHLER' : 'alles ok'); process.exit(bad ? 1 : 0);
})();
