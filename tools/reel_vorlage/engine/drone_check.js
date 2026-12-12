// Prueft, ob die Drohne zu den Schluesselwort-Zeitpunkten am Zielelement ist.
// node drone_check.js --build <Ordner/build> [--json out.json] [--tol 45] [--chrome pfad] [--old dir]
// Ausgabe: je Cue Zeit, Abstand (css-px, 540x960; x2 = 1080x1920), Ankunftszeit relativ zum Wort.
const path = require('path'); const fs = require('fs');
let pw; try { pw = require('playwright'); } catch (e) { pw = require('playwright-core'); }
(async () => {
  const a = process.argv.slice(2); const opt = (n, d) => { const i = a.indexOf(n); return i >= 0 ? a[i + 1] : d; };
  const tol = parseFloat(opt('--tol', '45')); const chrome = opt('--chrome', process.env.CHROME || '');
  const dir = path.resolve(opt('--dir', __dirname)); const build = opt('--build', '');
  const b = await pw.chromium.launch(chrome ? {executablePath: chrome} : {});
  const ctx = await b.newContext({viewport: {width: 540, height: 960}, deviceScaleFactor: 1}); const p = await ctx.newPage();
  p.on('pageerror', e => console.log('PAGEERROR', e.message));
  await p.goto('file://' + path.join(dir, 'reel.html') + '?fmt=9x16' + (build ? '&v=' + encodeURIComponent(path.resolve(build)) : '') + '&cf=' + encodeURIComponent('file:///nonexistent')); await p.evaluate(() => window.ready);
  const res = await p.evaluate(() => {
    const out = [];
    for (const c of window.CHECKS) {
      const m = window.droneMeasure(c.tc, c);
      // Ankunft: erster Zeitpunkt in [t-0.4, t+1.0] mit Abstand < 45
      let arr = null; for (let k = -12; k <= 30; k++) { const q = window.droneMeasure(c.t + k / 30, c); if (q && q.dist < 45) { arr = k / 30; break; } }
      out.push({id: c.id, scene: c.scene, w: c.w, off: +(c.tc - c.t).toFixed(3), t: +c.t.toFixed(2), dist: m ? +m.dist.toFixed(1) : null, arrive: arr, cx: m && +m.cx.toFixed(0), cy: m && +m.cy.toFixed(0), rect: m && m.rect});
    }
    return out;
  });
  let bad = 0;
  for (const r of res) { const ok = r.dist != null && r.dist < tol && r.arrive != null && r.arrive <= 0.35; if (!ok) bad++;
    console.log((ok ? 'ok   ' : 'FEHL ') + r.id.padEnd(12) + 't=' + r.t.toFixed(2).padStart(6) + '  Abstand ' + String(r.dist).padStart(6) + ' px  Ankunft ' + (r.arrive == null ? '--' : (r.arrive >= 0 ? '+' : '') + r.arrive.toFixed(2) + ' s')); }
  console.log(`\n${res.length} Pruefpunkte, ${bad} Verstoesse (Toleranz ${tol} css-px = ${tol * 2} px bei 1080x1920)`);
  const j = opt('--json', ''); if (j) fs.writeFileSync(j, JSON.stringify(res, null, 1));
  await b.close();
})();
