// Beute: Gegner fallen, Gold und Ausrüstung springen heraus, ein legendäres Stück wird angelegt
const { start, l3, flash } = require('./game');
const { io } = require('./lib');
(async () => {
  const g = await start(), p = g.p;
  await g.stage('ritter', 6, { hud: true, rar: 0, ilvl: 5 }); await p.waitForTimeout(2500);
  await g.face(0); await g.wave(['ogre', 'skel', 'runner', 'skel', 'ghoul'], 6, { a0: 0, arc: 1.2, d: 150, dd: 50, lv: 10, hp: 60 }); await g.skip(.5);
  const R = g.rec('beute'), DUR = 4.6; let st = 0;
  await p.keyboard.down('Space');
  await R.run(DUR, async t => {
    if (st === 0 && t >= .1) { st = 1; await g.skill('wirbel'); }
    if (st === 1 && t >= .55) { st = 2; await p.evaluate(() => { const r = window.__rm, H = r.H, x = H.x + 150, y = H.y, push = (o, i, n) => { const a = -1.2 + 2.4 * i / n, v = 90 + Math.random() * 90; r.loot.push(Object.assign({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v * .7, z: 0, vz: 220 + Math.random() * 80, age: 0 }, o)); };
      for (let i = 0; i < 16; i++) push({ t: 'gold', amt: 25 }, i, 16);
      push({ t: 'item', it: r.makeItem(22, 2, .5, 'helm', 2) }, 2, 9); push({ t: 'item', it: r.makeItem(23, 3, .5, 'ruestung', 3) }, 6, 9); push({ t: 'item', it: r.makeItem(26, 4, .8, 'waffe', 4) }, 4, 9); }); await p.keyboard.up('Space'); await p.keyboard.down('KeyD'); }
    if (st === 2 && t >= 1.75) { st = 3; await p.keyboard.up('KeyD'); }
    if (st === 3 && t >= 2.75) { st = 4; await p.evaluate(() => { const b = [...document.querySelectorAll('#stack .toast button')]; for (const x of b.reverse()) x.click(); }); }
    if (st === 4 && t >= 3.45) { st = 5; await p.evaluate(() => window.__rm.openMenu('eq')); }
    await g.ov(l3('Finde legendäre Beute', 'Sechs Stufen · von Gewöhnlich bis Mythisch', io(t, 3.4, .3, .25), true) + flash(Math.max(0, .5 - t * 4) + Math.max(0, .35 - Math.abs(t - 3.45) * 5)));
  });
  await R.done(); await g.close();
})();
