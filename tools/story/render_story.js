// Bild fuer Bild rendern: node render_story.js <outdir> [--fmt 9x16|16x9] [--from s] [--to s] [--workers n] [--prep]
// --prep: nur events.json/scenes.json schreiben. Bilder: JPEG (Qualitaet 94) mit 30 fps, deterministisch aus render(t).
const {chromium} = require('playwright');
const path = require('path'); const fs = require('fs');
(async () => {
  const a = process.argv.slice(2); const out = a[0];
  const opt = (n, d) => { const i = a.indexOf(n); return i >= 0 ? a[i + 1] : d; };
  const fmt = opt('--fmt', '9x16'); const workers = parseInt(opt('--workers', '3'));
  const [w, h] = fmt === '16x9' ? [960, 540] : [540, 960];
  const work = path.resolve(__dirname, '../../film/out_story/work');
  const url = 'file://' + path.resolve(__dirname, 'story.html') + '?fmt=' + fmt;
  const b = await chromium.launch();
  const mk = async () => { const ctx = await b.newContext({viewport: {width: w, height: h}, deviceScaleFactor: 2}); const p = await ctx.newPage();
    p.on('pageerror', e => console.log('PAGEERROR', e.message)); await p.goto(url); await p.evaluate(() => window.ready); return p; };
  const p0 = await mk();
  const info = await p0.evaluate(() => ({ev: window.EVENTS, sc: window.SCENES, ch: window.CHAPTERS, total: window.TL.total}));
  if (fmt === '9x16') { fs.writeFileSync(path.join(work, 'events.json'), JSON.stringify(info.ev)); fs.writeFileSync(path.join(work, 'scenes.json'), JSON.stringify(info.sc)); }
  if (a.includes('--prep')) { console.log('events', info.ev.length, 'scenes', info.sc.length); await b.close(); return; }
  fs.mkdirSync(out, {recursive: true});
  const fps = 30; const f0 = Math.round(parseFloat(opt('--from', '0')) * fps), f1 = Math.min(Math.ceil(info.total * fps), Math.round(parseFloat(opt('--to', '999')) * fps));
  const pages = [p0]; for (let i = 1; i < workers; i++) pages.push(await mk());
  let next = f0; const t0 = Date.now();
  await Promise.all(pages.map(async p => { for (;;) { const f = next++; if (f >= f1) break;
    await p.evaluate(t => window.render(t), f / fps);
    await p.screenshot({path: path.join(out, 'f' + String(f).padStart(5, '0') + '.jpg'), type: 'jpeg', quality: 94});
    if (f % 150 === 0) console.log('frame', f, '/', f1, ((Date.now() - t0) / 1000).toFixed(0) + 's'); } }));
  console.log('fertig', f1 - f0, 'Bilder in', ((Date.now() - t0) / 1000).toFixed(0), 's');
  await b.close();
})();
