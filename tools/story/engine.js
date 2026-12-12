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

// ---- Maskottchen: kleine orange FPV-Drohne ----
const droneG = G(illu, {id: 'drone'});
const dsh = ell(droneG, 6, 30, 22, 7, 'ln', {}); dsh.style.fill = 'rgba(0,0,0,.35)'; dsh.style.stroke = 'none';
const dBody = G(droneG, {class: 'glowa'});
const rotors = [];
[[-20, -16, 1], [20, -16, -1], [-20, 16, -1], [20, 16, 1]].forEach(([x, y, d], i) => {
  line(dBody, 0, 0, x * 0.9, y * 0.9, 'ln', {}).setAttribute('style', 'stroke:#a8431a;stroke-width:3;');
  const rg = G(dBody); rg.setAttribute('transform', `translate(${x} ${y})`);
  const disc = circ(rg, 0, 0, 11.5, 'ln', {}); disc.setAttribute('style', 'fill:rgba(255,120,60,.16);stroke:rgba(255,150,100,.55);stroke-width:1.1;');
  const bl = G(rg); line(bl, -11, 0, 11, 0, 'ln', {}).setAttribute('style', 'stroke:#fff;stroke-width:1.8;opacity:.92;'); line(bl, 0, -11, 0, 11, 'ln', {}).setAttribute('style', 'stroke:#fff;stroke-width:1.2;opacity:.25;');
  circ(rg, 0, 0, 2.2, 'ln', {}).setAttribute('style', 'fill:#2a1a14;stroke:none;');
  rotors.push({bl, d, k: 880 + i * 57});
});
const bodyR = rect(dBody, -8.5, -13, 17, 27, 6, 'ln', {}); bodyR.setAttribute('style', 'fill:#ff6a2b;stroke:#ffc2a3;stroke-width:1.6;');
rect(dBody, -5.5, -3, 11, 11, 3, 'ln', {}).setAttribute('style', 'fill:#c8481a;stroke:none;');
const cam = circ(dBody, 0, -11, 4.2, 'ln', {}); cam.setAttribute('style', 'fill:#14100e;stroke:#fff;stroke-width:1.4;');
circ(dBody, -1.3, -12.3, 1.1, 'ln', {}).setAttribute('style', 'fill:#fff;stroke:none;');
circ(dBody, -4, 11.5, 1.5, 'ln', {}).setAttribute('style', 'fill:#fff;stroke:none;'); circ(dBody, 4, 11.5, 1.5, 'ln', {}).setAttribute('style', 'fill:#ff3b3b;stroke:none;');
const trail = []; for (let i = 0; i < 14; i++) trail.push(el('line', {stroke: '#ff6a2b', 'stroke-width': 3, 'stroke-linecap': 'round', opacity: 0}, illu));
illu.insertBefore(droneG, null);   // ueber den Spuren
function dscaleAt(t) {
  let s0 = 1.0;
  for (const k of DSCALE) { if (t >= k.t1) s0 = k.s; else if (t > k.t0) { s0 = lerp(s0, k.s, E.io((t - k.t0) / (k.t1 - k.t0))); break; } else break; }
  return s0;
}
function dscale1(t) {   // zurueck auf Normalgroesse am Anfang jeder Szene ohne Eintrag
  return dscaleAt(t);
}
function renderDrone(t) {
  const p = dpos(t), p2 = dpos(t + 0.04), p0 = dpos(t - 0.04);
  const vx = (p2[0] - p0[0]) / 0.08, vy = (p2[1] - p0[1]) / 0.08;
  let rot = clamp(vx * 0.07, -24, 24);
  let sc = 1.3 * dscaleAt(t), oy = 2.6 * Math.sin(t * 3.1), ox = 1.4 * Math.sin(t * 2.3 + 1);
  const sc0 = scenes.find(s => t >= s.t0 && t < s.t1 && s.bank); if (sc0) rot += sc0.bank(t);
  for (const f of DFX) {
    const d = t - f.t; if (d < 0 || d > 0.9) continue;
    if (f.type === 'pop') sc *= 1 + 0.32 * Math.exp(-d * 6) * Math.cos(d * 22);
    if (f.type === 'spin') rot += 360 * E.io(clamp(d / 0.6));
    if (f.type === 'nod') oy += -10 * Math.exp(-d * 6) * Math.sin(d * 18);
  }
  // Eintritt: Drohne erscheint mit Feder
  sc *= clamp(spring(t, 0.0, 12, 0.6), 0, 1.5);
  T(droneG, p[0] + ox, p[1] + oy, sc, rot);
  rotors.forEach((r, i) => r.bl.setAttribute('transform', `rotate(${((t * r.k * r.d) % 360).toFixed(1)})`));
  const sp = Math.hypot(vx, vy);
  trail.forEach((l, i) => {
    const a = dpos(t - 0.42 * (1 - i / trail.length)), b = dpos(t - 0.42 * (1 - (i + 1) / trail.length));
    l.setAttribute('x1', a[0]); l.setAttribute('y1', a[1]); l.setAttribute('x2', b[0]); l.setAttribute('y2', b[1]);
    l.setAttribute('opacity', (clamp(sp / 260) * 0.5 * (i / trail.length)).toFixed(3)); l.setAttribute('stroke-width', (1 + 3.4 * i / trail.length).toFixed(2));
  });
}

// ---- Titel ----
const titlesEl = document.getElementById('titles');
scenes.forEach(s => {
  const d = document.createElement('div'); d.className = 'tb'; d.style.top = LAY.titleY + 'px'; d.style.display = 'none';
  d.innerHTML = s.title.map(l => `<div class="tl" style="font-size:${LAY.titleSize}px"><span>${l}</span></div>`).join('') + '<div class="rule"></div>';
  titlesEl.appendChild(d); s.tEl = d;
});
document.fonts.load('800 40px Mont'); document.fonts.load('700 33px Mont'); document.fonts.load('700 14px Mono');
function fitTitles() {
  scenes.forEach(s => { s.tEl.style.display = ''; s.tEl.querySelectorAll('.tl span').forEach(sp => { sp.style.transform = ''; const w = sp.getBoundingClientRect().width; if (w > LAY.titleMaxW) sp.style.transform = `scale(${(LAY.titleMaxW / w).toFixed(3)})`; }); s.tEl.style.display = 'none'; });
}
function renderTitles(t) {
  scenes.forEach((s, i) => {
    const vis = t >= s.t0 && t < s.t1 + 0.3;
    if (!vis) { if (s.tEl.style.display !== 'none') s.tEl.style.display = 'none'; return; }
    s.tEl.style.display = '';
    const a = E.out(prog(t, s.t0 + 0.08, 0.5)); const o = i < scenes.length - 1 ? E.io(prog(t, scenes[i + 1].t0, 0.25)) : 0;
    const v = a * (1 - o);
    s.tEl.style.opacity = v.toFixed(3);
    s.tEl.style.transform = `translateY(${((1 - a) * 18 - o * 14).toFixed(2)}px)`;
    s.tEl.style.filter = `blur(${((1 - a) * 7 + o * 6).toFixed(2)}px)`;
    const r = s.tEl.querySelector('.rule'); r.style.width = (56 * E.out(prog(t, s.t0 + 0.3, 0.5)) * (1 - o)).toFixed(1) + 'px';
  });
}

// ---- Untertitel (Karaoke) ----
const subsEl = document.getElementById('subs'); subsEl.style.top = LAY.subY + 'px';
const chunks = [];
function makeChunks() {
  TLD.beats.forEach(b => {
    const words = b.words; const tot = words.reduce((a, w) => a + w.w.length + 1, 0);
    const n = Math.max(1, Math.ceil((tot - 1) / LAY.maxc)); const per = tot / n;
    const lines = Array.from({length: n}, () => []); let cum = 0;
    words.forEach(w => { const l = w.w.length + 1; const li = Math.min(n - 1, Math.floor((cum + l / 2) / per)); lines[li].push(w); cum += l; });
    lines.filter(l => l.length).forEach(ws => {
      const d = document.createElement('div'); d.className = 'line'; d.style.fontSize = LAY.subSize + 'px';
      d.innerHTML = ws.map(() => '<div class="box"></div>').join('') + ws.map(w => `<span class="w">${w.w}</span>`).join('');
      subsEl.appendChild(d);
      chunks.push({ws, el: d, boxes: [...d.querySelectorAll('.box')], spans: [...d.querySelectorAll('.w')], t0: ws[0].s, t1: ws[ws.length - 1].e});
    });
  });
  chunks.sort((a, b) => a.t0 - b.t0);
  chunks.forEach(c => { // Messen
    c.el.style.visibility = 'hidden'; c.el.style.opacity = 0;
    const W0 = c.el.getBoundingClientRect().width;
    const sc = W0 > LAY.subMaxW ? LAY.subMaxW / W0 : 1; c.sc = sc; c.W0 = W0;
    c.rects = c.spans.map(sp => ({x: sp.offsetLeft, w: sp.offsetWidth}));
    c.boxes.forEach((bx, i) => { bx.style.left = c.rects[i].x + 'px'; bx.style.width = c.rects[i].w + 'px'; bx.style.opacity = 0; });
    c.es = []; c.ws.forEach((w, i) => c.es.push(i === 0 ? w.s : Math.max(w.s, c.es[i - 1] + 0.075)));   // jedes Wort min. 2 Bilder
    c.el.style.marginLeft = (-W0 / 2) + 'px';
  });
}
function renderSubs(t) {
  let cur = -1; chunks.forEach((c, i) => { if (c.t0 <= t + 0.0) cur = i; });
  chunks.forEach((c, i) => { if (i !== cur && c.el.style.visibility !== 'hidden') { c.el.style.visibility = 'hidden'; c.el.style.opacity = 0; } });
  if (cur < 0) return;
  const c = chunks[cur], nx = chunks[cur + 1];
  const vin = E.out(prog(t, c.t0 - 0.04, 0.14));
  let vout = 0;
  if (!nx || nx.t0 - c.t1 > 0.35) vout = prog(t, c.t1 + 0.4, 0.25);
  const v = vin * (1 - vout);
  c.el.style.visibility = v > 0.001 ? 'visible' : 'hidden'; c.el.style.opacity = v.toFixed(3);
  c.el.style.transform = `translateY(${((1 - vin) * 8).toFixed(2)}px) scale(${c.sc.toFixed(4)})`;
  // Aktives Wort: je Wort eine eigene Box, weich ueberblendet (kein Gleiten, jedes Wort mind. 2 Bilder sichtbar)
  const es = c.es;
  c.ws.forEach((w, i) => {
    const on = E.out(prog(t, es[i] - 0.02, 0.05));
    const offT = i < c.ws.length - 1 ? es[i + 1] - 0.02 : Math.max(c.t1 + 0.14, es[i] + 0.2);
    const off = i < c.ws.length - 1 ? E.io(prog(t, offT, 0.05)) : E.io(prog(t, offT, 0.12));
    const al = on * (1 - off);
    c.boxes[i].style.opacity = al.toFixed(3);
    const spoken = t >= es[i] - 0.015 ? 1 : 0;
    const base = spoken ? 0.97 : 0.33; const dark = al > 0.5;
    c.spans[i].style.color = dark ? 'rgb(11,12,14)' : `rgba(255,255,255,${base})`;
    c.spans[i].style.textShadow = al > 0.5 ? 'none' : '0 2px 14px rgba(0,0,0,.7)';
  });
}

// ---- Zeitleiste ----
const uiG = G(ui);
const X0 = LAY.tlX0, X1 = LAY.tlX1, Y = LAY.tlY;
const trk = line(uiG, X0, Y, X1, Y, 'ln', {}); trk.setAttribute('style', 'stroke:rgba(255,255,255,.22);stroke-width:2;');
const prg = line(uiG, X0, Y, X0, Y, 'ln', {}); prg.setAttribute('style', 'stroke:#f1f2f4;stroke-width:2.4;');
const chapters = [['hook', 0], ['1', bs('E1') - 0.32], ['2', bs('Q1') - 0.32], ['finte', bs('F1') - 0.32], ['haken', bs('N1') - 0.32], ['ende', bs('S1') - 0.32]];
const chEl = chapters.map(([n, t]) => {
  const x = X0 + (X1 - X0) * t / TOTAL; const g = G(uiG);
  const w = n.length * 7.4 + 12;
  line(g, x, Y - 8, x, Y + 4, 'ln', {}).setAttribute('style', 'stroke:rgba(255,255,255,.5);stroke-width:1.6;');
  const bx = Math.min(x, X1 - w); rect(g, bx, Y - 30, w, 19, 5, 'ln', {}).setAttribute('style', 'fill:rgba(0,0,0,.35);stroke:rgba(255,255,255,.4);stroke-width:1.2;');
  const tt = txt(g, bx + w / 2, Y - 16.5, n, 'mono', 11.5); return {g, t, tt};
});
const head = circ(uiG, X0, Y, 6, 'ln', {}); head.setAttribute('style', 'fill:#fff;stroke:none;filter:drop-shadow(0 0 6px rgba(255,255,255,.8));');
const tcur = txt(uiG, X0, Y + 28, '0:00 / 0:00', 'mono', 12.5, 'start'); tcur.style.fill = '#aeb2ba';
const ttl = txt(uiG, X1, Y + 28, 'fpv koblenz: die story', 'mono', 12.5, 'end'); ttl.style.fill = '#aeb2ba';
const fmt = s => Math.floor(s / 60) + ':' + String(Math.floor(s % 60)).padStart(2, '0');
function renderUI(t) {
  const x = X0 + (X1 - X0) * clamp(t / TOTAL);
  prg.setAttribute('x2', x); head.setAttribute('cx', x);
  tcur.textContent = fmt(t) + ' / ' + fmt(TOTAL);
  let act = 0; chEl.forEach((c, i) => { if (c.t <= t + 0.01) act = i; });
  chEl.forEach((c, i) => { c.tt.style.fill = i === act ? '#ffffff' : '#7b808a'; c.g.setAttribute('opacity', i === act ? 1 : 0.85); });
}

// ---- Gesamt ----
function render(t) {
  scenes.forEach((s, i) => {
    const vis = t >= s.t0 - 0.02 && t < s.t1 + 0.02;
    if (!vis) { if (s.g.style.display !== 'none') s.g.style.display = 'none'; return; }
    s.g.style.display = '';
    const a = E.out(prog(t, s.t0, 0.4)), o = i < scenes.length - 1 ? E.io(prog(t, s.t1 - 0.3, 0.3)) : 0;
    const op = a * (1 - o);
    s.g.setAttribute('opacity', op.toFixed(3));
    const sc = 0.97 + 0.03 * a + 0.025 * o;
    s.g.setAttribute('transform', `translate(270 440) scale(${sc.toFixed(4)}) translate(-270 -440)`);
    s.update(t, t - s.t0, op);
  });
  renderFS(t); renderDrone(t); renderTitles(t); renderSubs(t); renderUI(t);
  const bl = document.getElementById('bloom'); bl.style.opacity = (1 + 0.5 * bloomNight).toFixed(2);
  const f = Math.round(t * 30);
  document.getElementById('grain').style.transform = `translate(${(f * 37) % 40 - 20}px,${(f * 91) % 40 - 20}px)`;
}
window.render = render;
window.EVENTS = EV; window.ATMO = ATMO; window.CLIPUSE = CLIPUSE; window.CLIPSRC = CLIPSRC;
window.SCENES = scenes.map(s => ({id: s.id, t0: s.t0, t1: s.t1}));
window.CHAPTERS = chapters;
// Pruefung Drohne/Ziel (drone_check.js): Abstand Drohnenmitte zur Zielbox (css-px)
window.CHECKS = CHECKS;
window.droneMeasure = (t, c) => {
  render(t); const d = dBody.getBoundingClientRect(); const cx = d.left + d.width / 2, cy = d.top + d.height / 2;
  let r = null; if (c.el) { const b = c.el.getBoundingClientRect(); r = {l: b.left, t: b.top, r: b.right, b: b.bottom}; }
  else if (c.box) r = {l: c.box[0], t: c.box[1], r: c.box[0] + c.box[2], b: c.box[1] + c.box[3]};
  if (!r) return null;
  const dx = Math.max(r.l - cx, 0, cx - r.r), dy = Math.max(r.t - cy, 0, cy - r.b);
  return {dist: Math.hypot(dx, dy), cx, cy, rect: r};
};
window.ready = (async () => {
  await document.fonts.ready; await document.fonts.load('800 40px Mont'); await document.fonts.load('700 14px Mono');
  // Rauschen fuer die Koernung
  const cv = document.createElement('canvas'); cv.width = cv.height = 256; const cx = cv.getContext('2d'); const id = cx.createImageData(256, 256); const r = seeded(99);
  for (let i = 0; i < 256 * 256; i++) { const v = Math.floor(r() * 255); id.data[i * 4] = v; id.data[i * 4 + 1] = v; id.data[i * 4 + 2] = v; id.data[i * 4 + 3] = 255; }
  cx.putImageData(id, 0, 0); document.getElementById('grain').style.backgroundImage = `url(${cv.toDataURL()})`;
  fitTitles(); makeChunks(); render(0); return true;
})();
