// Einzelbilder zur Kontrolle: node snap.js out_dir t1 t2 ... [--fmt 16x9]
const {chromium} = require('playwright');
const path = require('path');
(async () => {
  const args = process.argv.slice(2); const out = args.shift();
  let fmt = '9x16'; const i = args.indexOf('--fmt'); if (i >= 0) { fmt = args[i + 1]; args.splice(i, 2); }
  const [w, h] = fmt === '16x9' ? [960, 540] : [540, 960];
  const b = await chromium.launch(); const ctx = await b.newContext({viewport: {width: w, height: h}, deviceScaleFactor: 2});
  const p = await ctx.newPage(); p.on('console', m => console.log('console:', m.text())); p.on('pageerror', e => console.log('PAGEERROR', e.message));
  await p.goto('file://' + path.resolve(__dirname, 'story.html') + '?fmt=' + fmt); await p.evaluate(() => window.ready);
  for (const t of args) { await p.evaluate(t => window.render(t), parseFloat(t)); await p.screenshot({path: `${out}/f_${t}.png`}); }
  await b.close();
})();
