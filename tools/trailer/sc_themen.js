// Schnelle Schnitte durch verschiedene Dungeon-Welten. node sc_themen.js <nr>
const { start, l3, flash } = require('./game');
const { io } = require('./lib');
const DEF = [['jaeger', 2, ['runner', 'ghoul', 'slime']], ['magier', 4, ['magma', 'fireslime', 'skel']], ['schurke', 8, ['ghoul', 'slime', 'shaman']], ['ritter', 24, ['frostghoul', 'iceslime', 'frostmage']], ['magier', 33, ['shade', 'sknight', 'shade']]];
(async () => {
  const k = +process.argv[2], [cls, level, kinds] = DEF[k], g = await start(), p = g.p;
  await g.stage(cls, level, { dx: -150 }); await p.waitForTimeout(2500);
  const name = await p.evaluate(() => window.__rm.LV.def.n);
  await g.face(0); await g.wave(kinds, 9, { a0: 0, arc: 1.6, d: 300, dd: 200, lv: 14 }); await g.skip(.7);
  const R = g.rec('th_' + k), DUR = .9; const SK = { jaeger: 'multi', magier: 'feuer', schurke: 'faecher', ritter: 'wirbel' }[cls];
  await p.keyboard.down('KeyD'); await p.keyboard.down('Space');
  await R.run(DUR, async (t, i) => { if (i === 3) await g.skill(SK); await g.ov(l3(name, 'Dungeon ' + (level + 1) + ' von 38', io(t, DUR, .15, .15)) + flash(Math.max(0, .45 - t * 5))); });
  await p.keyboard.up('KeyD'); await p.keyboard.up('Space'); await R.done(); await g.close();
})();
