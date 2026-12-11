// Einzelbilder zur Kontrolle: node snap.js out_dir t1 t2 ... [--fmt 16x9] [--cf dir] [--chrome pfad] [--scale 2]
const path = require('path');
let pw; try { pw = require('playwright'); } catch (e) { pw = require('playwright-core'); }
const {chromium} = pw;
(async () => {
  const args = process.argv.slice(2); const out = args.shift();
  const take = (n, d) => { const i = args.indexOf(n); if (i < 0) return d; const v = args[i + 1]; args.splice(i, 2); return v; };
  const fmt = take('--fmt', '9x16'); const cf = path.resolve(take('--cf', path.resolve(__dirname, '../../film/out_story/clipframes')));
  const chrome = take('--chrome', process.env.CHROME || ''); const scale = parseFloat(take('--scale', '2'));
  const [w, h] = fmt === '16x9' ? [960, 540] : [540, 960];
  const b = await chromium.launch(chrome ? {executablePath: chrome} : {}); const ctx = await b.newContext({viewport: {width: w, height: h}, deviceScaleFactor: scale});
  const p = await ctx.newPage(); p.on('console', m => console.log('console:', m.text())); p.on('pageerror', e => console.log('PAGEERROR', e.message));
  await p.goto('file://' + path.resolve(__dirname, 'story.html') + '?fmt=' + fmt + '&cf=' + encodeURIComponent('file://' + cf)); await p.evaluate(() => window.ready);
  for (const t of args) { await p.evaluate(async t => { window.render(t); await window.flushDecodes(); }, parseFloat(t)); await p.screenshot({path: `${out}/f_${t}.png`}); }
  await b.close();
})();
