// Bild fuer Bild rendern: node render_story.js <outdir> [--fmt 9x16|16x9] [--from s] [--to s] [--workers n] [--prep]
//   [--work dir] [--cf dir] [--scale 1|2] [--chrome pfad]
// --prep: schreibt events/scenes/atmo/usage.json nach <work>. Bilder: JPEG (Qualitaet 94), 30 fps, deterministisch aus render(t).
// Playwright: im Container "playwright", auf dem Mac "playwright-core" mit installiertem Chrome (--chrome oder CHROME).
const path = require('path'); const fs = require('fs');
let pw; try { pw = require('playwright'); } catch (e) { pw = require('playwright-core'); }
const {chromium} = pw;
(async () => {
  const a = process.argv.slice(2); const out = a[0];
  const opt = (n, d) => { const i = a.indexOf(n); return i >= 0 ? a[i + 1] : d; };
  const build = opt('--build', '');
  const fmt = opt('--fmt', '9x16'); const workers = parseInt(opt('--workers', '3')); const scale = parseFloat(opt('--scale', '2'));
  const [w, h] = fmt === '16x9' ? [960, 540] : [540, 960];
  const work = path.resolve(opt('--work', path.resolve(build || '.')));
  const cf = path.resolve(opt('--cf', path.resolve(work, 'clipframes')));
  const chrome = opt('--chrome', process.env.CHROME || '');
  const page = opt('--page', 'reel.html'); const ver = opt('--v', ''); // --build <Ordner mit thema.js/timeline.js> (reel.html)
  const url = 'file://' + path.resolve(__dirname, page) + '?fmt=' + fmt + (build ? '&v=' + encodeURIComponent(path.resolve(build)) : ver ? '&v=' + ver : '') + '&cf=' + encodeURIComponent('file://' + cf);
  const b = await chromium.launch(chrome ? {executablePath: chrome} : {});
  const mk = async () => { const ctx = await b.newContext({viewport: {width: w, height: h}, deviceScaleFactor: scale}); const p = await ctx.newPage();
    p.on('pageerror', e => console.log('PAGEERROR', e.message)); await p.goto(url); await p.evaluate(() => window.ready); return p; };
  const p0 = await mk();
  const info = await p0.evaluate(() => ({ev: window.EVENTS, sc: window.SCENES || [], at: window.ATMO, us: {use: window.CLIPUSE, src: window.CLIPSRC}, ch: window.CHAPTERS || [], total: window.TL.total}));
  fs.mkdirSync(work, {recursive: true});
  if (fmt === '9x16') {
    fs.writeFileSync(path.join(work, ver ? 'events_' + ver + '.json' : 'events.json'), JSON.stringify(info.ev)); fs.writeFileSync(path.join(work, ver ? 'scenes_' + ver + '.json' : 'scenes.json'), JSON.stringify(info.sc));
    fs.writeFileSync(path.join(work, ver ? 'atmo_' + ver + '.json' : 'atmo.json'), JSON.stringify(info.at)); fs.writeFileSync(path.join(work, ver ? 'usage_' + ver + '.json' : 'usage.json'), JSON.stringify(info.us, null, 1));
  }
  if (a.includes('--prep')) { console.log('events', info.ev.length, 'scenes', info.sc.length, 'atmo', info.at.length, 'usages', Object.keys(info.us.use).length); await b.close(); return; }
  fs.mkdirSync(out, {recursive: true});
  const fps = 30; const f0 = Math.round(parseFloat(opt('--from', '0')) * fps), f1 = Math.min(Math.ceil(info.total * fps), Math.round(parseFloat(opt('--to', '999')) * fps));
  const step = parseInt(opt('--step', '1'));
  const pages = [p0]; for (let i = 1; i < workers; i++) pages.push(await mk());
  let next = f0; const t0 = Date.now();
  await Promise.all(pages.map(async p => { for (;;) { const f = next; next += step; if (f >= f1) break;
    await p.evaluate(async t => { window.render(t); await window.flushDecodes(); }, f / fps);
    await p.screenshot({path: path.join(out, 'f' + String(f).padStart(5, '0') + '.jpg'), type: 'jpeg', quality: 94});
    if (f % 150 === 0) console.log('frame', f, '/', f1, ((Date.now() - t0) / 1000).toFixed(0) + 's'); } }));
  console.log('fertig', Math.ceil((f1 - f0) / step), 'Bilder in', ((Date.now() - t0) / 1000).toFixed(0), 's');
  await b.close();
})();
