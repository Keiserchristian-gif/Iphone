// Teil 1 des Motors: Buehne, Szenenzeiten, Vollbild-Ebene (Teil 2: engine_2.js, dazwischen das Maskottchen)
// ===== Motor: Aufbau, Drohne, Titel, Untertitel, Zeitleiste, render(t) =====
const stage = document.getElementById('stage');
stage.style.width = LAY.W + 'px'; stage.style.height = LAY.H + 'px';
const main = document.getElementById('main'); main.setAttribute('width', LAY.W); main.setAttribute('height', LAY.H); main.setAttribute('viewBox', `0 0 ${LAY.W} ${LAY.H}`);
const ui = document.getElementById('ui'); ui.setAttribute('width', LAY.W); ui.setAttribute('height', LAY.H); ui.setAttribute('viewBox', `0 0 ${LAY.W} ${LAY.H}`);
const illu = G(main, {id: 'illu'});
illu.setAttribute('transform', `translate(${LAY.illuCx - 270 * LAY.illuS} ${LAY.illuCy - 440 * LAY.illuS}) scale(${LAY.illuS})`);
document.getElementById('grain').style.width = (LAY.W + 40) + 'px'; document.getElementById('grain').style.height = (LAY.H + 40) + 'px';

// Szenenzeiten
scenes.sort((a, b) => bs(a.b0) - bs(b.b0));
scenes.forEach((s, i) => { s.t0 = i === 0 ? 0 : bs(s.b0) - 0.32; });
scenes.forEach((s, i) => { s.t1 = i < scenes.length - 1 ? scenes[i + 1].t0 + 0.3 : TOTAL + 0.1; });
scenes.forEach(s => { s.g = G(illu, {id: 'sc-' + s.id}); s.update = s.init(s.g, s); });
DSEG.sort((a, b) => a.t0 - b.t0);
// Vollbild-Ebene
const fsEl = document.getElementById('fs');
FS.forEach(f => {
  const d = document.createElement('div'); d.className = 'it'; d.style.display = 'none'; fsEl.appendChild(d);
  const inner = document.createElement('div'); inner.style.cssText = 'position:absolute;inset:0'; d.appendChild(inner);
  const dim = document.createElement('div'); dim.style.cssText = 'position:absolute;inset:0;background:#020306;opacity:0'; d.appendChild(dim);
  f.el = d; f.inner = inner; f.dimEl = dim; f.upd = clipStack(inner, f.segs);
});
function renderFS(t) {
  let tx = 0;
  FS.forEach(f => {
    const fin = f.fin || 0.4, fout = f.fout || 0.3;
    const ein = prog(t, f.tIn, fin), aus = prog(t, f.tOut - fout, fout);
    const a = (f.whipIn ? clamp(ein * 3) : E.out(ein)) * (1 - (f.whipOut ? clamp((aus - 0.5) * 2) : E.io(aus)));
    if (a <= 0.002) { f.el.style.display = 'none'; return; }
    f.el.style.display = ''; f.el.style.opacity = a.toFixed(3); f.upd(t);
    let x = 0, bl = f.blur ? f.blur(t) : 0;
    if (f.whipIn && ein < 1) { const e = E.out(ein); x += (1 - e) * 55; bl += (1 - e) * 22; }
    if (f.whipOut && aus > 0) { const e = E.io(aus); x -= e * 45; bl += e * 22; }
    f.el.style.transform = x ? `translateX(${x.toFixed(2)}%)` : '';
    const dm = f.dim ? f.dim(t) : 0; f.dimEl.style.opacity = dm.toFixed(3);
    f.inner.style.filter = bl > 0.05 ? `blur(${bl.toFixed(2)}px)` : '';
    tx = Math.max(tx, a * (f.text ? f.text(t) : 1) * (1 - 0.6 * dm));
  });
  document.getElementById('gtop').style.opacity = tx.toFixed(3); document.getElementById('gbot').style.opacity = tx.toFixed(3);
}

