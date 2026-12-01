// neue Dungeons: betreten, Gegner aufwecken, Boss ansehen; Fehler sammeln
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype');
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('console', m => m.type() === 'error' && errs.push(m.text())); p.on('pageerror', e => errs.push('PAGEERR ' + e.message + '\n' + (e.stack || '').split('\n').slice(0, 4).join('\n')));
  await p.goto('http://127.0.0.1:' + port + '/');
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(400);
  await p.evaluate(() => { const r = window.__rm; r.chooseCls('ritter'); r.prog.max = 38; });
  await p.waitForSelector('#levels:not([hidden]) #wmNodes .wn[data-i]'); // nach der Heldenwahl steht die Weltkarte; betreten wird unten direkt über __rm.enterLevel
  const list = (process.argv[2] || '8,12,16,20,24,26,31,33,37').split(',').map(Number);
  for (const i of list) {
    const info = await p.evaluate(i => { const r = window.__rm; r.enterLevel(i); r.H.inv = 9999; const L = r.LV, c = {}; for (const e of r.enemies) c[e.kind === 'boss' ? 'BOSS:' + e.spr : e.kind] = (c[e.kind === 'boss' ? 'BOSS:' + e.spr : e.kind] || 0) + 1; return { n: L.def.n, lv: L.def.lv, th: L.th.n, mod: L.def.mod, rooms: L.rooms.length, total: L.total, c }; }, i);
    console.log(i + 1, JSON.stringify(info));
    await p.waitForTimeout(1200);
    // zu jeder Gruppe springen und kämpfen lassen
    const groups = await p.evaluate(() => window.__rm.LV.allGroups.length);
    for (let g = 0; g < groups; g += Math.max(1, Math.floor(groups / 4))) {
      await p.evaluate(g => { const r = window.__rm, G = r.LV.allGroups[g], R = G.room; r.H.x = R.cx; r.H.y = R.cy + 60; r.H.inv = 9999; r.H.hp = r.H.maxHp; for (const e of G.list) e.aggro = true; }, g);
      await p.waitForTimeout(2600);
      if (g === 0) await p.screenshot({ path: __dirname + '/lv_' + (i + 1) + '_a.png' });
    }
    await p.evaluate(() => { const r = window.__rm, b = r.LV.leader, R = b.room; r.H.x = R.cx; r.H.y = R.cy + 200; b.aggro = true; r.H.inv = 9999; });
    await p.waitForTimeout(5200); await p.screenshot({ path: __dirname + '/lv_' + (i + 1) + '_b.png' });
    await p.evaluate(() => { const b = window.__rm.LV.leader; b.hp = b.maxHp * .3; }); await p.waitForTimeout(4200);
    const st = await p.evaluate(() => { const r = window.__rm; return { foes: r.enemies.filter(e => !e.dead).length, t: Math.round(r.LV.t), hz: r.hazards.length }; });
    console.log('   ', JSON.stringify(st), 'errors', errs.length);
  }
  await p.evaluate(() => { const r = window.__rm; r.openMenu('dng'); }); await p.waitForTimeout(500); await p.screenshot({ path: __dirname + '/lv_list.png' });
  console.log('errors', errs.slice(0, 8)); await b.close(); srv.close();
})();
