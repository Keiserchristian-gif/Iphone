const { chromium } = require('playwright');
const fs = require('fs');
const src = fs.readFileSync('/home/user/Iphone/prototype/spieltest.html', 'utf8');
const html = '<!doctype html><html><head><meta charset="utf-8"><base href="file:///home/user/Iphone/prototype/"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + src + '</body></html>';
fs.writeFileSync(__dirname + '/t.html', html);
(async () => {
  const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 844, height: 390 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('console', m => m.type() === 'error' && errs.push(m.text())); p.on('pageerror', e => errs.push('PAGEERR ' + e.message + '\n' + e.stack));
  await p.goto('file://' + __dirname + '/t.html');
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(300); await p.evaluate(() => window.__rm.chooseCls('ritter'));
  for (let i = 0; i < 8; i++) {
    const info = await p.evaluate(i => { const r = window.__rm; r.prog.max = 8; r.enterLevel(i); const L = r.LV; let bad = 0; for (const q of L.pts) { const o = { x: q.x, y: q.y }; r.wclamp(o, 16); if (o.x !== q.x || o.y !== q.y) bad++; } const out = r.enemies.filter(e => { const o = { x: e.x, y: e.y }; r.wclamp(o, 1); return o.x !== e.x || o.y !== e.y; }).length; const cells = new Set(L.rooms.map(R => R.gx + ',' + R.gy)); return { n: L.def.n, rooms: L.rooms.length, uniq: cells.size, types: L.rooms.map(R => R.type[0]).join(''), foes: L.total, props: L.props.length, bad, out, leader: L.leader.name, hp: L.leader.maxHp }; }, i);
    await p.waitForTimeout(500);
    console.log(i + 1, JSON.stringify(info));
  }
  await p.screenshot({ path: __dirname + '/v8_land.png' });
  // Tod und Wiedereinstieg
  await p.evaluate(() => { const r = window.__rm; r.enterLevel(1); r.H.hp = 1; const e = r.enemies[0]; r.H.x = e.x + 30; r.H.y = e.y; });
  await p.waitForFunction(() => window.__rm.H.dead, null, { timeout: 15000 }).catch(() => console.log('nicht gestorben'));
  await p.waitForTimeout(300); await p.screenshot({ path: __dirname + '/v8_dead.png' });
  await p.click('#respawn'); await p.waitForTimeout(500);
  console.log('respawn', JSON.stringify(await p.evaluate(() => { const r = window.__rm; return { dead: r.H.dead, hp: r.H.hp, pos: [r.H.x, r.H.y] }; })));
  // Pause per Taste, Tab-Wechsel, Dungeon verlassen
  await p.keyboard.press('Escape'); await p.waitForTimeout(300); await p.screenshot({ path: __dirname + '/v8_land_menu.png' });
  await p.click('[data-a="leave"]'); await p.waitForTimeout(300);
  console.log('levels visible', await p.evaluate(() => !document.getElementById('levels').hidden));
  await p.click('#lvMenu'); await p.waitForTimeout(300); await p.click('[data-k="opt"]'); await p.waitForTimeout(200);
  await p.click('[data-a="close"]'); await p.waitForTimeout(300);
  console.log('back to levels', await p.evaluate(() => !document.getElementById('levels').hidden && document.getElementById('inv').hidden));
  console.log('errors', errs.slice(0, 5)); await b.close();
})();
