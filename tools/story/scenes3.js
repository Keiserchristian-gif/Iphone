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
  go(s.t0 + 0.1, s.t0 + 0.8, [ax + cw / 2 + 30, 560], {arc: 30}); go(tF, tF + 0.6, [ax + cw / 2 + 10, cy0 - 38], {arc: -20});
  ev(s.t0 + 0.3, 'pop'); ev(s.t0 + 0.55, 'pop', 0.7); ev(tF, 'tick');
  return (t, lt) => {
    D(cA, E.out(prog(lt, 0.1, 0.7))); D(cB, E.out(prog(lt, 0.25, 0.7))); O(fA, prog(lt, 0.4, 0.4)); O(fB, prog(lt, 0.5, 0.4));
    T(lA, 0, 0, 1); lA.setAttribute('opacity', spring(t, s.t0 + 0.5, 14, 0.5) > 0 ? clamp(spring(t, s.t0 + 0.5, 14, 0.5)) : 0);
    lB.setAttribute('opacity', clamp(spring(t, s.t0 + 0.65, 14, 0.5)));
    gB.setAttribute('opacity', lerp(1, 0.45, E.io(prog(t, tE, 0.5)))); [fB, lB].forEach(e => e.style.opacity = lerp(1, 0.45, E.io(prog(t, tE, 0.5))));
    O(fc, prog(t, tE + 0.1, 0.5)); O(cap, prog(t, tF, 0.4));
  };
}});

scene({id: 'finte2', b0: 'F2', b1: 'F2', title: ['A ERWARTET', 'B BEKOMMEN'], init(g, s) {
  const ax = 95, bx = 285, cy0 = 300, cw = 160, ch = 232;
  const gA = G(g); const gl = G(gA, {class: 'glow'});
  rect(gl, ax, cy0, cw, ch, 20, 'ln', {}); rect(gA, ax, cy0, cw, ch, 20, 'fs', {});
  txt(gA, ax + cw / 2, cy0 + 110, 'A', 'mont', 96); fakeCity(gA, ax + cw / 2, cy0 + 200, 0.95, 'dash');
  const gB = G(g); const bglow = G(gB, {class: 'glow'});
  const back = G(bglow); rect(back, bx, cy0, cw, ch, 20, 'ln'); rect(back, bx, cy0, cw, ch, 20, 'fs', {}); txt(back, bx + cw / 2, cy0 + 110, 'B', 'mont', 96);
  const front = G(bglow); const ff = rect(front, bx, cy0, cw, ch, 20, 'fw', {}); ff.style.filter = 'drop-shadow(0 0 16px rgba(255,255,255,.65))';
  mapFace(front, bx + cw / 2, cy0 + 100, 0.95);
  const lab = txt(front, bx + cw / 2, cy0 + 204, 'ECHT', 'mont', 26); lab.style.fill = '#0d0e11';
  const lab2 = txt(front, bx + cw / 2, cy0 + 224, 'amtlich vermessen', 'mono', 11); lab2.style.fill = '#2b2e35';
  const dashp = el('path', {d: `M${ax + cw / 2 + 20} ${cy0 + 280} Q ${(ax + bx + cw) / 2} ${cy0 + 340} ${bx + cw / 2 - 10} ${cy0 + 280}`, class: 'dash'}, g);
  dashp.style.stroke = '#ff6a2b';
  const cap = chip(g, bx + cw / 2, cy0 + 272 + 36, 'amtliche daten');
  const tFl = s.t0 + 0.55, tB = W('F2', 'bekommst');
  const dx0 = ax + cw / 2 + 20, dx1 = bx + cw / 2 - 10, dy = cy0 + 280;
  go(s.t0 + 0.05, tFl, [dx0, dy], {from: dend(), arc: 0}); fly(tFl, tFl + 0.9, u => [lerp(dx0, dx1, u), dy + 60 * Math.sin(Math.PI * u)], E.io);
  dfx(tFl + 0.9, 'pop'); ev(tFl + 0.35, 'chime'); ev(s.t0 + 0.1, 'tick', 0.5);
  return (t, lt) => {
    const f = prog(t, tFl, 0.6); const k = E.io(f);
    const sx = Math.abs(Math.cos(Math.PI * k)); const frontOn = k > 0.5;
    T(gB, bx + cw / 2, cy0 + ch / 2, 1, 0); gB.setAttribute('transform', `translate(${bx + cw / 2} ${cy0 + ch / 2}) scale(${Math.max(sx, 0.001).toFixed(4)} ${(1 + 0.06 * Math.sin(Math.PI * k)).toFixed(3)}) translate(${-(bx + cw / 2)} ${-(cy0 + ch / 2)})`);
    back.style.display = frontOn ? 'none' : ''; front.style.display = frontOn ? '' : 'none';
    gA.setAttribute('opacity', lerp(0.9, 0.26, E.io(prog(t, tFl - 0.1, 0.6))).toFixed(3));
    D(dashp, 1); dashp.style.strokeDasharray = ''; dashp.style.strokeDashoffset = ''; dashp.setAttribute('opacity', 0.9 * prog(t, tFl - 0.2, 0.4));
    O(cap, prog(t, tFl + 0.7, 0.4));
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
  go(s.t0 + 0.1, layers[0].t, [488, 250], {arc: 30});
  go(layers[1].t, layers[1].t + 0.5, [48, 330], {arc: -30}); go(layers[2].t, layers[2].t + 0.5, [488, 420], {arc: 30}); go(layers[3].t, layers[3].t + 0.5, [48, 612], {arc: -30});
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

scene({id: 'haus', b0: 'F4', b1: 'F4', title: ['HAUS FÜR HAUS', 'AM ECHTEN PLATZ'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const mx0 = 75, mx1 = 465, my0 = 262, my1 = 612;
  const gridH = [0, 1, 2, 3].map(i => line(g, mx0, my0 + 30 + i * 100, mx1, my0 + 30 + i * 100, 'l3', {}));
  const gridV = [0, 1, 2, 3].map(i => line(g, mx0 + 40 + i * 100, my0, mx0 + 40 + i * 100, my1, 'l3', {}));
  const frame = rect(gl, mx0 - 10, my0 - 10, mx1 - mx0 + 20, my1 - my0 + 20, 22, 'l2');
  const river = path(gl, 'M65 560 C150 500 220 600 290 520 C360 440 410 470 475 380', 'ln'); river.style.strokeWidth = 5; river.style.opacity = 0.9;
  const river2 = path(g, 'M65 584 C150 524 220 624 290 544 C360 464 410 494 475 404', 'l3');
  const rnd = seeded(21), hs = [];
  for (let c = 0; c < 4; c++) for (let r = 0; r < 3; r++) {
    const cx0 = mx0 + 40 + c * 100 + 12, cy0 = my0 + 30 + r * 100 + 12;   // Block zwischen den Strassen
    const slots = [[0, 0], [44, 0], [0, 44], [44, 44]];
    slots.forEach(([ox, oy]) => { if (rnd() < 0.22) return;
      const w = 24 + rnd() * 14, h = 20 + rnd() * 14; hs.push({x: cx0 + ox + rnd() * (40 - w + 8), y: cy0 + oy + rnd() * (40 - h + 8), w, h}); });
  }
  hs.sort((a, b) => (a.x + a.y * 0.4) - (b.x + b.y * 0.4));
  const tH = W('F4', 'Haus'), tP = W('F4', 'echten');
  const hel = hs.map((h, i) => { const e = rect(g, -h.w / 2, -h.h / 2, h.w, h.h, 3, 'l2', {}); e.style.fill = 'rgba(255,255,255,.14)'; e.style.stroke = '#dfe1e6'; h.t = tH - 0.05 + i * (tP - tH + 0.3) / hs.length; return e; });
  hs.forEach(h => ev(h.t, 'tick', 0.18));
  const pg = G(g, {class: 'glowa'}); const pn = pinIcon(pg, 'acs'); pn.querySelectorAll('*').forEach(e => { e.style.stroke = '#ff6a2b'; });
  const pt = hs[Math.floor(hs.length * 0.55)];
  const ring1 = circ(g, pt.x, pt.y, 10, 'acs', {}), ring2 = circ(g, pt.x, pt.y, 10, 'acs', {});
  fly(s.t0 + 0.1, be('F4') + 0.1, u => [lerp(90, 450, u), 330 + 90 * Math.sin(u * Math.PI * 3.2) + 60 * u], E.io);
  go(be('F4') + 0.1, be('F4') + 0.6, [pt.x + 70, pt.y - 60], {arc: -20});
  ev(tP, 'pop'); ev(s.t0 + 0.3, 'pop');
  return (t, lt) => {
    [...gridH, ...gridV].forEach((e, i) => D(e, prog(lt, 0.1 + i * 0.05, 0.5))); D(frame, E.out(prog(lt, 0.05, 0.8))); D(river, prog(lt, 0.3, 0.9)); D(river2, prog(lt, 0.5, 0.9));
    hs.forEach((h, i) => { const k = spring(t, h.t, 17, 0.5); hel[i].setAttribute('transform', `translate(${h.x + h.w / 2} ${h.y + h.h / 2}) scale(${Math.max(k, 0.001).toFixed(3)})`); hel[i].style.display = k > 0 ? '' : 'none'; });
    const pk = spring(t, tP + 0.15, 14, 0.5); const drop = (1 - E.out(prog(t, tP + 0.05, 0.3))) * -60;
    T(pg, pt.x, pt.y - 22 + drop, pk);
    [ring1, ring2].forEach((r, i) => { const u = prog(t, tP + 0.3 + i * 0.25, 0.9); r.setAttribute('r', (10 + 44 * E.out(u)).toFixed(2)); r.setAttribute('opacity', (u > 0 && u < 1 ? 0.8 * (1 - u) : 0).toFixed(3)); r.style.display = (u > 0 && u < 1) ? '' : 'none'; });
  };
}});
