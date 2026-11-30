// Bosskampf gegen den letzten Boss, mit Anzeige
const { start, l3, flash } = require('./game');
const { io } = require('./lib');
(async () => {
  const g = await start(), p = g.p;
  await g.stage('ritter', 37, { hud: true, room: 'keep', lv: 40, ilvl: 60 }); await p.waitForTimeout(3000);
  console.log(await p.evaluate(() => { const r = window.__rm, b = r.enemies.find(e => e.kind === 'boss'); for (const R of r.LV.rooms) R.seen = true; for (const B of r.LV.bars) B.open = true; r.H.x = b.x - 330; r.H.y = b.y + 30; window.__b = b; return b.name + ' hp ' + b.maxHp; }));
  await g.skip(.4);
  const SEQ = [[1.0, 'sturm'], [1.8, 'wirbel'], [2.7, 'spalt'], [3.6, 'zorn'], [4.7, 'wirbel'], [5.5, 'sturm'], [6.2, 'spalt']];
  const R = g.rec('boss'), DUR = 8.0; let k = 0, dead = false;
  await p.evaluate(() => { window.__b.aggro = true; });
  await p.keyboard.down('KeyD'); await p.keyboard.down('Space');
  await R.run(DUR, async (t, i) => {
    if (i === 22) await p.keyboard.up('KeyD');
    while (k < SEQ.length && t >= SEQ[k][0]) { await g.skill(SEQ[k][1]); k++; }
    if (!dead) await p.evaluate(f => { const b = window.__b, r = window.__rm; r.H.hp = r.H.maxHp; if (!b.dead) b.hp = Math.min(b.hp, Math.max(b.maxHp * .03, b.maxHp * f)); }, 1 - Math.max(0, t - .9) / 5.9);
    if (!dead && t >= 6.85) { dead = true; await p.evaluate(() => { window.__b.hp = 1; }); await g.skill('zorn'); }
    await g.ov(l3('Stelle dich 38 Bossen', 'Jeder mit eigenen Angriffen', io(t - 1.6, 4.4, .3, .3), true));
  });
  await p.keyboard.up('Space'); await R.done(); await g.close();
})();
