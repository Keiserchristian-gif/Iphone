// Dungeon-Formen und besondere Räume: Aufbau prüfen, jede Besonderheit auslösen, Fehler sammeln
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('console', m => m.type() === 'error' && errs.push(m.text())); p.on('pageerror', e => errs.push('PAGEERR ' + e.message + '\n' + (e.stack || '').split('\n').slice(0, 4).join('\n')));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(400);
  await p.evaluate(() => { const r = window.__rm; r.chooseCls('ritter'); r.prog.max = 38; r.gainXp(1); while (r.H.lv < 30) r.gainXp(4000); for (const sl of ['waffe', 'ruestung', 'helm', 'ring']) { const it = r.makeItem(40, 3, 0, sl); r.H.bag.push(it); r.equip(it); } });
  const list = (process.argv[2] || '0,1,2,3,4,5,7,12').split(',').map(Number);
  // prüft, ob alle Räume vom Eingang aus erreichbar sind (über sich berührende Rechtecke)
  const reach = () => p.evaluate(() => { const L = window.__rm.LV, R = L.rects, seen = new Set([0]), q = [0]; const touch = (a, b) => a.x < b.x + b.w + 1 && a.x + a.w + 1 > b.x && a.y < b.y + b.h + 1 && a.y + a.h + 1 > b.y; while (q.length) { const i = q.pop(); for (let j = 0; j < R.length; j++) if (!seen.has(j) && touch(R[i], R[j])) { seen.add(j); q.push(j); } } let ov = 0; const rm = L.rooms; for (let i = 0; i < rm.length; i++) for (let j = i + 1; j < rm.length; j++) if (rm[i].x < rm[j].x + rm[j].w && rm[i].x + rm[i].w > rm[j].x && rm[i].y < rm[j].y + rm[j].h && rm[i].y + rm[i].h > rm[j].y) ov++; return { rects: R.length, erreichbar: seen.size, ueberlappendeRaeume: ov }; });
  for (const i of list) {
    const info = await p.evaluate(i => { const r = window.__rm; r.enterLevel(i); r.H.inv = 9999; const L = r.LV; return { n: L.def.n, lay: L.lay, haupt: L.groups.length, neben: L.rooms.filter(R => R.type === 'side').map(R => R.sp), typen: L.rooms.map(R => R.type[0] + (R.amb ? '!' : '') + (R.nook ? '+' : '')).join(''), bars: L.bars.map(b => b.kind), gegner: L.total, dieb: r.enemies.some(e => e.kind === 'dieb'), kisten: L.props.filter(q => q.brk).length, pfad: L.path.length + '/' + L.pidx.join(',') }; }, i);
    console.log(i + 1, JSON.stringify(info), JSON.stringify(await reach()));
    await p.waitForTimeout(700); await p.screenshot({ path: __dirname + '/dng_' + (i + 1) + '_map.png', clip: { x: 270, y: 0, width: 120, height: 150 } });
    // jede Besonderheit auslösen
    const sides = await p.evaluate(() => window.__rm.LV.rooms.map((R, k) => R.type === 'side' ? k : -1).filter(k => k >= 0));
    for (const k of sides) {
      const sp = await p.evaluate(k => { const r = window.__rm, R = r.LV.rooms[k]; r.H.inv = 9999; r.H.hp = r.H.maxHp; if (R.sp === 'tresor') { r.LV.key = true; const b = R.bar; r.H.x = b.x + b.w / 2 + (R.cx > b.x ? -40 : 40); r.H.y = b.y + b.h / 2; } else if (R.sp === 'schrein') { r.H.x = R.shrine.x; r.H.y = R.shrine.y + 70; } else if (R.chest) { for (const e of R.G.list) e.dead = true; r.H.x = R.chest.x; r.H.y = R.chest.y + 50; } else { r.H.x = R.cx; r.H.y = R.cy + 40; } return R.sp; }, k);
      await p.waitForTimeout(900);
      if (sp === 'tresor') { await p.evaluate(k => { const r = window.__rm, R = r.LV.rooms[k]; r.H.x = R.chest.x; r.H.y = R.chest.y + 50; }, k); await p.waitForTimeout(500); await p.evaluate(k => { const r = window.__rm, R = r.LV.rooms[k]; r.H.x = R.chest2.x; r.H.y = R.chest2.y + 50; }, k); await p.waitForTimeout(500); }
      if (sp === 'arena' || sp === 'fluch') { for (let w = 0; w < 5; w++) { await p.waitForTimeout(1300); if (w === 0) await p.screenshot({ path: __dirname + '/dng_' + (i + 1) + '_' + sp + '.png' }); await p.evaluate(k => { const r = window.__rm, R = r.LV.rooms[k]; for (const e of R.G.list) if (!e.dead) { e.hp = 1; e.x = r.H.x + 30; e.y = r.H.y; } r.useSkill('wirbel'); r.H.cd = {}; if (R.chest && R.chest.trig) { r.H.x = R.chest.x; r.H.y = R.chest.y + 50; } }, k); } await p.waitForTimeout(1500); }
      const st = await p.evaluate(k => { const r = window.__rm, R = r.LV.rooms[k]; return { sp: R.sp, truhe: R.chest ? R.chest.open : null, truhe2: R.chest2 ? R.chest2.open : null, schrein: R.shrine ? R.shrine.used + ':' + R.shrine.k : null, buff: r.H.buff ? r.H.buff.k : null, arena: R.arena ? R.arena.done + '/' + R.arena.wave : null, lock: !!r.LV.lock, beute: r.loot.filter(l => l.t === 'item').length, tasche: r.H.bag.length }; }, k);
      console.log('   ', JSON.stringify(st));
    }
    // Siegel: beide Wächterräume leeren, Tor muss aufgehen
    const seal = await p.evaluate(() => { const L = window.__rm.LV; if (!L.seal) return null; const before = L.seal.bar.open; for (const R of L.seal.rooms) for (const e of R.G.list) e.dead = true; return before; });
    if (seal !== null) { await p.waitForTimeout(600); console.log('    Siegel vorher offen:', seal, 'nachher:', await p.evaluate(() => window.__rm.LV.seal.bar.open)); }
    // Hinterhalt auslösen und Kisten zerschlagen
    const amb = await p.evaluate(() => { const r = window.__rm, G = r.LV.groups.find(G => G.amb); if (!G) return null; r.H.x = G.room.cx; r.H.y = G.room.cy; return G.room.ord; });
    if (amb) { await p.waitForTimeout(700); await p.screenshot({ path: __dirname + '/dng_' + (i + 1) + '_amb.png' }); console.log('    Hinterhalt in Raum', amb, 'Gegner erschienen:', await p.evaluate(a => window.__rm.LV.groups[a - 1].list.length, amb)); }
    const kist = await p.evaluate(() => { const r = window.__rm, c = r.LV.props.find(q => q.brk); if (!c) return null; const n = r.LV.props.filter(q => q.brk).length; r.H.x = c.x; r.H.y = c.y + 50; r.H.face = -Math.PI / 2; r.H.cd = {}; r.H.act = null; r.H.atkT = 0; r.useSkill('wirbel'); return n; });
    await p.waitForTimeout(900); if (kist) console.log('    Kisten vorher', kist, 'nachher', await p.evaluate(() => window.__rm.LV.props.filter(q => q.brk).length));
    console.log('    Fehler bisher', errs.length);
  }
  console.log('errors', errs.slice(0, 6)); await b.close(); srv.close();
})();
