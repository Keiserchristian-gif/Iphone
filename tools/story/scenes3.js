// ===== Szenen 2: Finte, Daten, Haus fuer Haus =====
function cardsAB(g, face) {   // gemeinsame Karten A/B; face: 'flipped' -> B zeigt Daten
  const A = G(g), Bc = G(g);
  return {A, Bc};
}
function fakeCity(parent, cx, cy, sc, cls) {   // "erfundene Stadt": gestrichelt, unregelmaessig
  const g = G(parent);
  const r = seeded(7); let x = cx - 56 * sc;
  for (let i = 0; i < 6; i++) { const w = (14 + r() * 12) * sc, h = (22 + r() * 38) * sc; path(g, `M${x} ${cy} V${cy - h} H${x + w} V${cy}`, cls || 'dash', {}); x += w + 2 * sc; }
  return g;
}
function mapFace(parent, cx, cy, sc) {   // Karten-Symbol dunkel auf hell (amtliche Daten)
  const g = G(parent); T(g, cx, cy, sc);
  const st = [[-60, -32, 60, -32], [-60, 4, 60, 4], [-60, 40, 60, 40], [-30, -62, -30, 66], [26, -62, 26, 66]];
  st.forEach(l => { const e = line(g, l[0], l[1], l[2], l[3], 'l2', {}); e.style.stroke = '#2b2e35'; });
  [[-52, -26, 18, 22], [-22, 10, 22, 24], [34, -24, 20, 20], [34, 12, 18, 22], [-54, 12, 16, 22]].forEach(h => { const e = rect(g, h[0], h[1], h[2], h[3], 2, 'l2', {}); e.style.stroke = '#14161a'; e.style.fill = 'rgba(20,22,26,.18)'; });
  const rv = path(g, 'M-62 -50 C-20 -10 20 -66 62 -20', 'ln'); rv.style.stroke = '#14161a'; rv.style.strokeWidth = 3.2;
  return g;
}
scene({id: 'finte1', b0: 'F1', b1: 'F1', title: ['SCHRITT 3', 'DIE FINTE'], init(g, s) {
  const ax = 95, bx = 285, cy0 = 300, cw = 160, ch = 232;
  const gA = G(g, {class: 'glow'}), gB = G(g, {class: 'glow'});
  const cA = rect(gA, ax, cy0, cw, ch, 20, 'ln'), cB = rect(gB, bx, cy0, cw, ch, 20, 'ln');
  const fA = rect(g, ax, cy0, cw, ch, 20, 'fs', {}), fB = rect(g, bx, cy0, cw, ch, 20, 'fs', {});
  const lA = txt(g, ax + cw / 2, cy0 + 110, 'A', 'mont', 96), lB = txt(g, bx + cw / 2, cy0 + 110, 'B', 'mont', 96);
  const fc = fakeCity(g, ax + cw / 2, cy0 + 200, 0.95, 'dash');
  const cap = chip(g, ax + cw / 2, cy0 + 272, 'erfundene stadt');
  const tE = W('F1', 'erwartest'), tF = W('F1', 'erfundene');
  cues('finte1', [{t: tE, at: [ax + cw / 2, cy0 - 36], box: [ax, cy0, cw, ch], w: ['F1', 'erwartest'], dep: s.t0},
                  {t: tF, at: [ax + cw / 2, cy0 + 322], el: cap, w: ['F1', 'erfundene']}], {start: s.t0, end: be('F1') + 0.3});
  ev(s.t0 + 0.3, 'pop'); ev(s.t0 + 0.55, 'pop', 0.7); ev(tF, 'tick');
  return (t, lt) => {
    D(cA, E.out(prog(lt, 0.1, 0.7))); D(cB, E.out(prog(lt, 0.25, 0.7))); O(fA, prog(lt, 0.4, 0.4)); O(fB, prog(lt, 0.5, 0.4));
    T(lA, 0, 0, 1); lA.setAttribute('opacity', spring(t, s.t0 + 0.5, 14, 0.5) > 0 ? clamp(spring(t, s.t0 + 0.5, 14, 0.5)) : 0);
    lB.setAttribute('opacity', clamp(spring(t, s.t0 + 0.65, 14, 0.5)));
    gB.setAttribute('opacity', lerp(1, 0.45, E.io(prog(t, tE, 0.5)))); [fB, lB].forEach(e => e.style.opacity = lerp(1, 0.45, E.io(prog(t, tE, 0.5))));
    O(fc, prog(t, tE + 0.1, 0.5)); O(cap, prog(t, tF, 0.4));
  };
}});


function isoBox(g, sx, sy, w, h, cls) {   // Quader auf iso-Flaeche; (sx,sy) Fusspunkt (Mitte)
  const top = [[sx, sy - h - w / 2], [sx + w, sy - h], [sx, sy - h + w / 2], [sx - w, sy - h]];
  const L = [[sx - w, sy - h], [sx, sy - h + w / 2], [sx, sy + w / 2], [sx - w, sy]];
  const R = [[sx + w, sy - h], [sx, sy - h + w / 2], [sx, sy + w / 2], [sx + w, sy]];
  const mk = (pts, f) => { const e = path(g, 'M' + pts.map(p => p.join(' ')).join(' L') + ' Z', 'l2', {}); e.style.fill = f; return e; };
  return [mk(L, 'rgba(255,255,255,.10)'), mk(R, 'rgba(255,255,255,.04)'), mk(top, 'rgba(255,255,255,.22)')];
}
scene({id: 'ebenen', b0: 'F3', b1: 'F3', title: ['ECHTE DATEN', 'VIER EBENEN'], init(g, s) {
  const cx = 270, ys = [300, 382, 464, 546], names = ['GEBÄUDE', 'GELÄNDE', 'LUFTBILD', 'OPENSTREETMAP'];
  const words = ['Gebäude', 'Gelände', 'Luftbild', 'Open'];
  const layers = [];
  for (let i = 3; i >= 0; i--) {                      // unten zuerst zeichnen (Tiefenordnung)
    const L = G(g); const gl = G(L, {class: 'glow'});
    const dia = path(gl, `M${cx - 112} ${ys[i]} L${cx} ${ys[i] - 56} L${cx + 112} ${ys[i]} L${cx} ${ys[i] + 56} Z`, 'ln', {});
    const fil = path(L, `M${cx - 112} ${ys[i]} L${cx} ${ys[i] - 56} L${cx + 112} ${ys[i]} L${cx} ${ys[i] + 56} Z`, 'fd', {}); fil.style.opacity = 0.94;
    L.insertBefore(fil, gl);
    const c = G(L);
    if (i === 0) { const r = seeded(3); [[-50, 4, 22, 34], [-10, 18, 20, 52], [34, 6, 24, 28], [-6, -12, 18, 22], [-38, -16, 16, 40]].forEach(b => isoBox(c, cx + b[0], ys[i] + b[1] - 6, b[2] * 0.55, b[3], '')); }
    if (i === 1) { [86, 68, 50, 32, 14].forEach((rx, k) => { const e = ell(c, cx - 6 + k * 3, ys[i], rx, rx / 2, 'l2', {}); e.style.strokeWidth = 1.5; }); }
    if (i === 2) { const r = seeded(11); const iso = G(c); iso.setAttribute('transform', `translate(${cx} ${ys[i]}) scale(1 .5) rotate(45)`);
      for (let a = 0; a < 7; a++) for (let b = 0; b < 7; b++) { const v = Math.floor(30 + r() * 90); const e = rect(iso, -77 + a * 22, -77 + b * 22, 21, 21, 1, 'l3', {}); e.style.fill = `rgb(${v},${v + 4},${v + 8})`; e.style.stroke = 'none'; } }
    if (i === 3) { const iso = G(c); iso.setAttribute('transform', `translate(${cx} ${ys[i]}) scale(1 .5) rotate(45)`);
      ['M-70 -30 H70', 'M-70 20 H70', 'M-30 -70 V70', 'M30 -70 V70', 'M-70 -60 L60 70', 'M-70 55 L-40 20'].forEach(d => { const e = path(iso, d, 'ln', {}); e.style.strokeWidth = 3; });
      [[-30, -30], [30, -30], [-30, 20], [30, 20]].forEach(p => circ(iso, p[0], p[1], 5, 'ln fd', {})); }
    const right = i % 2 === 0; const lx = right ? cx + 132 : cx - 132, ex = right ? cx + 112 : cx - 112;
    const ld = line(L, ex, ys[i], right ? lx - 4 : lx + 4, ys[i], 'l2', {});
    const lb = txt(L, lx, ys[i] + 5, names[i], 'mono', 14, right ? 'start' : 'end');
    layers[i] = {L, dia, c, ld, lb, t: W('F3', words[i], -0.12)};
    ev(layers[i].t + 0.1, 'pop');
  }
  const dAt = [[440, ys[0] - 44], [96, ys[1] - 44], [440, ys[2] - 44], [82, ys[3] - 44]];
  cues('ebenen', layers.map((l, i) => ({t: W('F3', words[i]), at: dAt[i], el: l.lb, w: ['F3', words[i]], dep: i ? undefined : s.t0})), {start: s.t0, end: be('F3') + 0.3});
  layers.forEach(l => dfx(l.t + 0.5, 'pop'));
  return (t, lt) => {
    layers.forEach((l, i) => {
      const k = spring(t, l.t, 13, 0.55); const a = clamp(prog(t, l.t, 0.25));
      l.L.setAttribute('opacity', a.toFixed(3)); l.L.setAttribute('transform', `translate(0 ${(-(1 - k) * 70).toFixed(2)})`);
      l.ld.setAttribute('opacity', prog(t, l.t + 0.2, 0.3)); l.lb.setAttribute('opacity', prog(t, l.t + 0.2, 0.3));
      l.L.style.display = a > 0 ? '' : 'none';
    });
  };
}});

