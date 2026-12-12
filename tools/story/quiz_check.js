// Pruefung des Nacht-Quiz: Sicherheitszone (x 45..450, y 135..625 in 540x960 = 90..900 / 270..1250 px) fuer Titel, Untertitel,
// Ortsnamen, Quellenzeile und Marke "SIMULATION"; optional Einzelbilder. node quiz_check.js <v> [--snap dir t1 t2 ...] [--chrome pfad] [--cf dir]
const path = require('path'); let pw; try { pw = require('playwright'); } catch (e) { pw = require('playwright-core'); }
(async () => {
  const a = process.argv.slice(2); const v = a[0]; const take = (n, d) => { const i = a.indexOf(n); if (i < 0) return d; const x = a[i + 1]; a.splice(i, 2); return x; };
  const chrome = take('--chrome', process.env.CHROME || ''); const cf = path.resolve(take('--cf', '../../film/out_story/clipframes_quiz'));
  const si = a.indexOf('--snap'); const snapDir = si >= 0 ? a[si + 1] : null; const snapT = si >= 0 ? a.slice(si + 2).map(parseFloat) : [];
  const b = await pw.chromium.launch(chrome ? {executablePath: chrome} : {}); const ctx = await b.newContext({viewport: {width: 540, height: 960}, deviceScaleFactor: snapDir ? 2 : 1}); const p = await ctx.newPage();
  p.on('pageerror', e => console.log('PAGEERROR', e.message));
  await p.goto('file://' + path.join(__dirname, 'quiz.html') + '?v=' + v + '&cf=' + encodeURIComponent('file://' + cf)); await p.evaluate(() => window.ready);
  const total = await p.evaluate(() => window.TL.total);
  const bad = await p.evaluate(async total => {
    const Z = window.ZONE, out = [], tol = 1.5; let n = 0, maxb = 0;
    for (let f = 0; f < Math.floor(total * 30); f++) {
      const t = f / 30; window.render(t);
      const els = [...document.querySelectorAll('#slot .si span, #subs .line .w, #simu, #src, .tname')];
      for (const e of els) {
        let o = 1, q = e; while (q && q.id !== 'stage') { const cs = getComputedStyle(q); if (cs.display === 'none' || cs.visibility === 'hidden') { o = 0; break; } o *= parseFloat(cs.opacity); q = q.parentElement; }
        if (o < 0.3) continue;
        const r = e.getBoundingClientRect(); n++;
        const t2 = e.closest('.tname') ? 0 : 1;   // Kachelnamen duerfen waehrend des Zooms aus der Zone laufen (dann ausgeblendet)
        if (r.left < Z.x0 - tol || r.right > Z.x1 + tol || r.top < Z.y0 - tol || r.bottom > Z.y1 + tol) out.push({t: +t.toFixed(2), el: (e.id || e.className || e.tagName) + ':' + (e.textContent || '').slice(0, 24), l: +r.left.toFixed(0), r: +r.right.toFixed(0), t0: +r.top.toFixed(0), b: +r.bottom.toFixed(0)});
      }
    }
    return {out, n};
  }, total);
  const seen = new Set(); const lst = bad.out.filter(o => { const k = o.el; if (seen.has(k)) return false; seen.add(k); return true; });
  console.log(`Zonenpruefung ${v}: ${bad.n} Messungen (Texte, alle Bilder), ${bad.out.length} Verletzungen in ${lst.length} Elementen`); lst.slice(0, 20).forEach(o => console.log('  ', JSON.stringify(o)));
  if (snapDir) for (const t of snapT) { await p.evaluate(async t => { window.render(t); await window.flushDecodes(); }, t); await p.screenshot({path: `${snapDir}/q_${v}_${t}.png`}); }
  await b.close();
})();
