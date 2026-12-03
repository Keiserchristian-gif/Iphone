const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r));
  const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('console', m => m.type() === 'error' && errs.push(m.text())); p.on('pageerror', e => errs.push('PAGEERR ' + e.message + '\n' + e.stack));
  await p.goto('http://127.0.0.1:' + srv.address().port + '/');
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(300); await p.evaluate(() => window.__rm.chooseCls('ritter'));
  const setup = kinds => p.evaluate(kinds => { const r = window.__rm; r.prog.max = 8; r.enterLevel(1); r.gainXp(3000); r.enemies.forEach(e => { if (e.kind !== 'boss') e.dead = true; }); r.H.x = 0; r.H.y = 40; r.H.hp = r.H.maxHp; kinds.forEach((k, i) => { const e = r.spawnEnemy(k[0], k[1], k[2], 3, false); e.aggro = true; }); return r.H.maxHp; }, kinds);
  // 1) ohne Blocken gegen zwei Krieger
  let max = await setup([['skel', 60, 10], ['skel', -60, 10]]); await p.waitForTimeout(5000);
  const a = await p.evaluate(() => Math.round(window.__rm.H.hp));
  // 2) mit Blocken
  max = await setup([['skel', 60, 10], ['skel', 55, 40]]); await p.keyboard.down('KeyC'); await p.waitForTimeout(2600); await p.screenshot({ path: __dirname + '/blk.png' }); await p.waitForTimeout(2400);
  const bl = await p.evaluate(() => Math.round(window.__rm.H.hp)); await p.keyboard.up('KeyC');
  console.log('Leben von', max, '| ohne Block', a, '| mit Block', bl, '| betäubt', await p.evaluate(() => window.__rm.enemies.filter(e => e.stun > 0).length));
  // 3) Deckung: Schütze hinter einer Säule
  const cov = await p.evaluate(() => { const r = window.__rm; r.enterLevel(1); r.enemies.forEach(e => { if (e.kind !== 'boss') e.dead = true; }); const ps = r.LV.props.filter(q => q.n === r.LV.th.pil), top = ps.reduce((m, q) => q.y > m.y ? q : m, ps[0]), pr = ps.filter(q => Math.abs(q.x - top.x) < 5 && q.y < top.y - 50 && top.y - q.y < 400)[0] || top; r.H.x = pr.x; r.H.y = pr.y - 75; r.H.hp = r.H.maxHp; const pos = { x: pr.x, y: pr.y + 190 }; r.wclamp(pos, 20); const e = r.spawnEnemy('archer', pos.x, pos.y, 3, false); e.aggro = true; e.sp = 0; window.__pr = pr; return [Math.round(pos.y - pr.y), r.H.maxHp]; });
  await p.waitForTimeout(6000); await p.screenshot({ path: __dirname + '/cover.png' });
  console.log('Schütze', cov[0], 'unter der Säule | hinter Säule: Leben', await p.evaluate(() => Math.round(window.__rm.H.hp)), 'von', cov[1]);
  await p.evaluate(() => { const r = window.__rm; r.H.x += 110; }); await p.waitForTimeout(5000);
  console.log('ohne Deckung: Leben', await p.evaluate(() => Math.round(window.__rm.H.hp)));
  // 4) Ansturm eines Ogers gegen eine Säule
  await p.evaluate(() => { const r = window.__rm, pr = window.__pr; r.enemies.forEach(e => { if (e.kind !== 'boss') e.dead = true; }); r.H.x = pr.x; r.H.y = pr.y - 80; r.H.hp = r.H.maxHp; let pos = null; for (const d of [[0, 1], [1, 0], [-1, 0], [0, -1], [.7, .7], [-.7, .7]]) { const a1 = { x: pr.x + d[0] * 310, y: pr.y - 10 + d[1] * 310 }, a2 = { x: a1.x, y: a1.y }, h1 = { x: pr.x - d[0] * 85, y: pr.y - 10 - d[1] * 85 }, h2 = { x: h1.x, y: h1.y }; r.wclamp(a2, 34); r.wclamp(h2, 20); if (!pos && Math.hypot(a2.x - a1.x, a2.y - a1.y) < 1 && Math.hypot(h2.x - h1.x, h2.y - h1.y) < 1) { pos = a1; r.H.x = h1.x; r.H.y = h1.y; } } if (!pos) pos = { x: pr.x, y: pr.y + 300 }; for (const q of r.LV.props.slice()) if (q !== pr && !q.deco && Math.hypot(q.x - pr.x, q.y - pr.y) < 420) r.LV.props.splice(r.LV.props.indexOf(q), 1); const e = r.spawnEnemy('ogre', pos.x, pos.y, 3, false); e.aggro = true; e.t2 = 0; });
  let st = 0; for (let i = 0; i < 40 && !st; i++) { await p.waitForTimeout(150); st = await p.evaluate(() => window.__rm.enemies.filter(e => e.kind === 'ogre' && e.stun > 0).length); }
  await p.screenshot({ path: __dirname + '/ogre_stun.png' }); console.log('Oger betäubt an Säule:', st === 1);
  console.log('errors', errs.slice(0, 5)); await b.close(); srv.close();
})();
