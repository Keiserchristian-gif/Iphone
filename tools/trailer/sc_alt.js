// Entstehung: frühere Stände des Spiels laufen lassen. node sc_alt.js <nr>
const path = require('path');
const { open, io } = require('./lib');
const { l3, flash } = require('./game');
const OLD = process.env.TRAILER_OLD;
const DEF = [
  { c: '54bc470', b: 'Der erste Prototyp', i: 'Tag 1 · Formen, Farben, ein Held', kinds: ['slime', 'wolf'] },
  { c: 'aa52e5b', b: 'Wenige Stunden später', i: 'Tag 1 · 3D-Figuren, Licht und Schatten', kinds: ['wolf', 'bandit'] },
  { c: '5d3b29b', b: 'Dungeons, Bosse, Beute', i: 'Tag 2 · aus der Wiese wird eine Welt', kinds: ['bandit', 'wolf', 'mage'] }];
(async () => {
  const k = +process.argv[2], D = DEF[k], g = await open(path.join(OLD, D.c, 'prototype')), p = g.p;
  await p.waitForFunction(() => { const s = document.getElementById('start'); return s && !s.disabled; }, null, { timeout: 30000 });
  await p.click('#start'); await p.waitForTimeout(800);
  if (await p.$('.lvc')) await p.click('.lvc');
  await p.waitForTimeout(5000); await p.evaluate(() => document.fonts.load('900 44px Cinzel').then(() => document.fonts.ready));
  await p.evaluate(kinds => { const r = window.__rm, H = r.H; H.inv = 9999; for (let i = 0; i < 7; i++) { try { const e = r.spawnEnemy(kinds[i % kinds.length], H.x + 170 + (i % 4) * 55, H.y + ((i * 37) % 160) - 80, 1); if (e) e.aggro = true; } catch (e) {} } }, D.kinds);
  await g.skip(.5);
  const R = g.rec('alt_' + k), DUR = 2.8;
  await p.keyboard.down('KeyD'); await p.keyboard.down('Space');
  await R.run(DUR, async (t, i) => { if (i === 24) await p.keyboard.up('KeyD'); if (i === 40) await p.keyboard.press('KeyE').catch(() => {}); await p.evaluate(() => { const H = window.__rm.H; H.hp = H.maxHp || H.hp; }); await g.ov(l3(D.b, D.i, io(t, DUR, .25, .3)) + flash(Math.max(0, .5 - t * 4))); });
  await R.done(); await g.close();
})();
