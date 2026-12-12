// "Vorher"-Messung: Drohnenabstand der alten Fassung (v2, aus git archive) zu den Zielboxen der neuen Pruefpunkte.
// node drone_check_old.js <alt-ordner mit story.html> <chk.json aus drone_check.js --json> [--chrome pfad]
const path = require('path'); const fs = require('fs');
let pw; try { pw = require('playwright'); } catch (e) { pw = require('playwright-core'); }
(async () => {
  const a = process.argv.slice(2); const dir = path.resolve(a[0]); const chk = JSON.parse(fs.readFileSync(a[1]));
  const ci = a.indexOf('--chrome'); const chrome = ci >= 0 ? a[ci + 1] : (process.env.CHROME || '');
  const b = await pw.chromium.launch(chrome ? {executablePath: chrome} : {});
  const ctx = await b.newContext({viewport: {width: 540, height: 960}, deviceScaleFactor: 1}); const p = await ctx.newPage();
  await p.goto('file://' + path.join(dir, 'story.html') + '?fmt=9x16&cf=' + encodeURIComponent('file:///nonexistent')); await p.evaluate(() => window.ready);
  const res = await p.evaluate(chk => chk.map(c => {
    let t0 = null;
    try { if (c.w && !c.w[1].startsWith('(')) t0 = W(c.w[0], c.w[1]); } catch (e) {}
    if (t0 == null) { const sc = window.SCENES.find(s => s.id === c.scene); t0 = sc.t0 + 0.1; }
    const tc = t0 + c.off; render(tc);
    const d = document.getElementById('drone').getBoundingClientRect(); const cx = d.left + d.width / 2, cy = d.top + d.height / 2;
    const r = c.rect; const dx = Math.max(r.l - cx, 0, cx - r.r), dy = Math.max(r.t - cy, 0, cy - r.b);
    return {id: c.id, dist: +Math.hypot(dx, dy).toFixed(1)};
  }), chk);
  const m = {}; res.forEach(r => m[r.id] = r.dist); fs.writeFileSync(a[1].replace('.json', '_alt.json'), JSON.stringify(m)); console.log(JSON.stringify(m));
  await b.close();
})();
