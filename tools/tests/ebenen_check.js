// Drei Ebenen je Dungeon: Treppe nur auf Ebene 1 und 2, Boss nur auf Ebene 3, Abstieg behält Zeit und Tränke (Leben füllt das Lager am Eingang ohnehin auf).
// node ebenen_check.js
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
  // Aufbau aller Ebenen aller Dungeons
  const bau = await p.evaluate(() => { const r = window.__rm, out = []; r.prog.max = 37; r.chooseCls('ritter');
    for (let i = 0; i < r.LEVELS.length; i++) for (let fl = 0; fl < 3; fl++) { r.enterLevel(i, fl); const L = r.LV, t = L.rooms.map(R => R.type);
      out.push({ i, fl, boss: t.filter(x => x === 'boss').length, st: t.filter(x => x === 'stairs').length, mini: t.filter(x => x === 'mini').length, rooms: t.length, stair: !!L.stairs, en: r.enemies.length }); }
    return out; });
  for (const o of bau) {
    if (o.fl < 2 && (o.boss || o.st !== 1 || !o.stair)) fail('Ebene ohne Treppe ' + JSON.stringify(o));
    if (o.fl === 2 && (o.boss !== 1 || o.st)) fail('Bossebene falsch ' + JSON.stringify(o));
    if (o.fl !== 1 && o.mini) fail('Mini außerhalb Ebene 2 ' + JSON.stringify(o));
    if (o.en < 8) fail('zu wenig Gegner ' + JSON.stringify(o));
  }
  console.log('Ebenen gebaut', bau.length, 'Räume je Ebene', Math.min(...bau.map(o => o.rooms)), '-', Math.max(...bau.map(o => o.rooms)));
  // Abstieg: Treppe gesperrt, solange Wächter leben, dann Ebene 2 mit gleichen Werten
  const a = await p.evaluate(() => { const r = window.__rm; r.enterLevel(3); const L = r.LV; r.H.inv = 1e9; L.t = 77; r.H.pots = 1; r.H.hp = Math.round(r.H.maxHp * .5); r.H.x = L.stairs.x; r.H.y = L.stairs.y; return { fl: L.fl, hp: r.H.hp }; });
  await p.waitForTimeout(700);
  const zu = await p.evaluate(() => window.__rm.LV.fl === 0 && !window.__rm.LV.desc);
  if (!zu) fail('Treppe ließ trotz Wächtern durch');
  await p.evaluate(() => { const r = window.__rm, L = r.LV; r.H.x = L.rooms[0].cx; r.H.y = L.rooms[0].cy; for (const e of L.stairs.R.G.list) if (!e.dead) r.kill(e); });
  await p.waitForTimeout(300);
  const fern = await p.evaluate(() => { const r = window.__rm, L = r.LV; return !L.desc && L.fl === 0; });
  if (!fern) fail('Abstieg ohne Treppe');
  await p.evaluate(hp => { const r = window.__rm, L = r.LV; r.H.x = L.rooms[0].cx; r.H.y = L.rooms[0].cy; r.H.hp = hp; r.H.pots = 1; r.descend(); }, a.hp);
  await p.waitForTimeout(1600);
  const n = await p.evaluate(() => { const r = window.__rm, L = r.LV; return { fl: L.fl, t: L.t, pots: r.H.pots, hp: r.H.hp, hud: document.getElementById('obj') ? document.getElementById('obj').innerText : '' }; });
  console.log('nach Abstieg', JSON.stringify(n));
  if (n.fl !== 1) fail('kein Abstieg'); if (n.t < 77) fail('Zeit verloren'); if (n.pots !== 1) fail('Tränke verändert');
  console.log('errors', errs.slice(0, 3), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
