// Dämonenjäger: Gleven in beiden Händen, Gleve werfen, Schattensprung, Klingenwirbel, Seelenernte, Dämonengestalt, Schleier, Set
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
  await p.screenshot({ path: OUT + '/dh_wahl.png' });
  const info = await p.evaluate(() => { const r = window.__rm, H = r.H; r.chooseCls('daemon'); r.prog.max = 99; while (H.lv < 12) r.gainXp(1e5); const w = r.makeItem(14, 0, 0, 'waffe'); w.r = 3; H.bag.push(w); r.equip(w); r.enterLevel(5); r.enemies.length = 0; r.LV.lock = null;
    const L = window.LAY.cls && window.LAY.cls.daemon; return { n: r.CLS.daemon.n, type: H.eq.waffe.type, an: L ? Object.keys(L.an).length : 0, trkl: L && L.trkl ? Object.keys(L.trkl).length : 0, def: r.CLS.daemon.defN }; });
  ok(info.n === 'Dämonenjäger' && info.type === 'glaive' && info.def === 'Schleier', 'Dämonenjäger mit Gleven · ' + JSON.stringify(info));
  ok(info.an >= 9 && info.trkl >= 9, 'eigene Figur mit Spur der linken Hand');
  await p.waitForTimeout(1500);
  for (const [nm, f] of [['run', 'r.inp.mx = 1; r.inp.my = 0;'], ['atk', 'r.inp.mx = 0; r.inp.atk = true;'], ['idle', 'r.inp.atk = false;']]) {
    await p.evaluate(f => { const r = window.__rm; eval(f); }, f); await p.waitForTimeout(nm === 'atk' ? 250 : 700); await p.screenshot({ path: OUT + '/dh_' + nm + '.png' });
  }
  // Schleier: etwa die Hälfte der Schläge geht daneben
  const ve = await p.evaluate(() => { const r = window.__rm, H = r.H; H.defCd = 0; r.useDef(); let miss = 0; for (let i = 0; i < 200; i++) { H.inv = 0; H.hp = H.maxHp; r.hurtHero(10, 0, { unblock: 1 }); if (H.hp === H.maxHp) miss++; } return { t: H.veilT, miss }; });
  ok(ve.t > 4 && ve.miss > 70 && ve.miss < 130, 'Schleier lässt Gegner verfehlen · ' + JSON.stringify(ve));
  // Fähigkeiten gegen eine Gruppe
  const sk = await p.evaluate(async () => {
    const r = window.__rm, H = r.H; H.inv = 1e9; H.veilT = 0; r.enemies.length = 0; const es = [];
    for (let i = 0; i < 5; i++) { const e = r.spawnEnemy('skel', H.x + 90 + i * 45, H.y + (i % 2 ? 30 : -30), 12, false); e.maxHp = e.hp = 1e9; e.dmg = 0; e.aggro = true; es.push(e); }
    const snap = () => es.map(e => e.hp), diff = a => es.map((e, i) => Math.round(a[i] - e.hp)), res = { hit: Math.round(H.dmg) };
    let a = snap(); H.cd.gleve = 0; r.useSkill('gleve'); await new Promise(q => setTimeout(q, 900)); res.gleve = diff(a);
    a = snap(); H.cd.dwirbel = 0; H.x = es[2].x - 20; H.y = es[2].y; r.useSkill('dwirbel'); await new Promise(q => setTimeout(q, 1300)); res.wirbel = diff(a);
    for (let k = 0; k < 40 && (H.act || H.leap || H.dashT > 0); k++) await new Promise(q => setTimeout(q, 50));
    H.face = 0; es.forEach((e, i) => { e.x = H.x + 70 + i * 40; e.y = H.y + (i % 2 ? 12 : -12); e.kx = e.ky = 0; e.stun = 1; }); r.inp.mx = 1; r.inp.my = 0; a = snap(); H.cd.dsprung = 0; r.useSkill('dsprung'); await new Promise(q => setTimeout(q, 150)); r.inp.mx = 0; await new Promise(q => setTimeout(q, 500)); res.sprung = diff(a);
    H.cd.gestalt = 0; H.hp = H.maxHp * .5; const h0 = H.hp; r.useSkill('gestalt'); res.heal = Math.round(H.hp - h0); res.form = H.formT; H.x = es[2].x; H.y = es[2].y + 40; a = snap(); await new Promise(q => setTimeout(q, 1100)); res.aura = diff(a);
    // Seelenernte
    const e = r.spawnEnemy('skel', H.x + 40, H.y, 1, false); e.hp = 1; H.hp = H.maxHp * .5; const h1 = H.hp; r.inp.atk = true; await new Promise(q => setTimeout(q, 600)); r.inp.atk = false; res.seele = Math.round(H.hp - h1); res.dead = e.dead;
    return res;
  });
  ok(sk.gleve.filter(v => v > 0).length >= 4, 'Gleve springt zwischen Gegnern · ' + JSON.stringify(sk.gleve));
  ok(sk.wirbel.filter(v => v > sk.hit * 2).length >= 3, 'Klingenwirbel trifft mehrfach rundum · ' + JSON.stringify(sk.wirbel));
  ok(sk.sprung.filter(v => v > 0).length >= 2, 'Schattensprung trifft auf dem Weg · ' + JSON.stringify(sk.sprung));
  ok(sk.form > 9 && sk.heal > 0 && sk.aura.some(v => v > 0), 'Dämonengestalt: heilt, Aura brennt · ' + JSON.stringify({ form: sk.form, heal: sk.heal, aura: sk.aura }));
  ok(sk.dead && sk.seele > 0, 'Seelenernte heilt beim Töten · ' + sk.seele);
  await p.screenshot({ path: OUT + '/dh_gestalt.png' });
  // Set
  const st = await p.evaluate(() => { const r = window.__rm, H = r.H; for (const sl of ['helm', 'ruestung', 'beine', 'stiefel']) { const it = r.makeSetItem(40, sl); H.bag.push(it); r.equip(it); } return { n: H.sb.n, soul: H.sb.soul, form: H.sb.form, name: r.SETS.daemon.n }; });
  ok(st.n === 4 && st.soul > 1 && st.form > 0, 'Set Aschenschwinge wirkt · ' + JSON.stringify(st));
  ok(!errs.length, 'keine Fehler · ' + errs.slice(0, 3).join(' | '));
  await b.close(); srv.close(); console.log(bad ? bad + ' FEHLER' : 'alles ok'); process.exit(bad ? 1 : 0);
})();
