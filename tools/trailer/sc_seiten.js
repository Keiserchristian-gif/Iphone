// Titel-, Zahlen- und Entstehungsseiten aufnehmen. node sc_seiten.js <name> <sekunden>
const path = require('path');
const { open } = require('./lib');
(async () => {
  const [name, sek] = [process.argv[2], +process.argv[3]];
  const g = await open(path.resolve(__dirname, '../..'), { page: '/tools/trailer/pages/' + name + '.html' }), p = g.p;
  await p.waitForLoadState('networkidle'); await p.evaluate(() => document.fonts.ready); await p.waitForTimeout(600);
  const R = g.rec('pg_' + name);
  await R.run(sek, async t => { await p.evaluate(t => window.frame(t), t); });
  await R.done(); await g.close();
})();
