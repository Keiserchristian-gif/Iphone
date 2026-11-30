// Vier Helden: je eine kurze Kampfszene. node sc_klassen.js [ritter|jaeger|magier|schurke]
const { start, l3, flash } = require('./game');
const { io } = require('./lib');
const DEF = {
  ritter: { n: 'Ritter', s: 'Nahkämpfer · Schild und Stahl', level: 3, kinds: ['skel', 'runner', 'ghoul', 'skel', 'dknight'], seq: [[.15, 'wirbel'], [1.0, 'spalt'], [1.85, 'zorn']], ring: true },
  jaeger: { n: 'Waldläufer', s: 'Fernkämpfer · Pfeile und Fallen', level: 13, kinds: ['ghoul', 'runner', 'skel', 'slime'], seq: [[.15, 'multi'], [.8, 'hagel'], [1.6, 'durch'], [2.4, 'multi']], ring: false },
  magier: { n: 'Magier', s: 'Flächenzauber · Feuer, Eis und Blitz', level: 5, kinds: ['frostghoul', 'skel', 'runner', 'iceslime'], seq: [[.1, 'meteor'], [.75, 'kette'], [1.5, 'feuer'], [2.3, 'blizzard']], ring: true },
  schurke: { n: 'Schurke', s: 'Hinterhalt · schnell und tödlich', level: 17, kinds: ['guard', 'runner', 'skel', 'bomber'], seq: [[.15, 'faecher'], [.9, 'tanz'], [2.3, 'faecher']], ring: true }
};
(async () => {
  for (const c of (process.argv[2] ? [process.argv[2]] : Object.keys(DEF))) {
    const D = DEF[c], g = await start(), p = g.p;
    console.log(c, JSON.stringify(await g.stage(c, D.level)));
    await p.waitForTimeout(2500);
    if (D.ring) await g.wave(D.kinds, 12, { d: 250, lv: 15 }); else await g.wave(D.kinds, 12, { a0: 0, arc: 1.3, d: 330, dd: 160, lv: 15 });
    if (!D.ring) await g.face(0);
    await g.skip(.9);
    const R = g.rec('kl_' + c), DUR = 3.3; let k = 0, w2 = false;
    await p.keyboard.down('Space');
    await R.run(DUR, async t => {
      while (k < D.seq.length && t >= D.seq[k][0]) { await g.skill(D.seq[k][1]); k++; }
      if (!w2 && t > 1.2) { w2 = true; if (D.ring) await g.wave(D.kinds, 10, { d: 300, lv: 15 }); else await g.wave(D.kinds, 10, { a0: 0, arc: 1.5, d: 380, dd: 140, lv: 15 }); }
      await g.ov(l3(D.n, D.s, io(t, DUR, .3, .35)) + flash(Math.max(0, .55 - t * 4)));
    });
    await p.keyboard.up('Space'); await R.done(); await g.close();
  }
})();
