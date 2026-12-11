// ===== Szenen 3: neuer Haken (Funke, Einstellungen, Nacht), Schleife, Schluss =====
scene({id: 'funke', b0: 'N1', b1: 'N1', title: ['SCHRITT 4', 'DER NEUE HAKEN'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const rg = G(gl); T(rg, 270, 525, 1.45);
  const body = rect(rg, -118, -66, 236, 132, 40, 'ln');
  const ant = path(rg, 'M84 -66 L102 -128', 'ln'); const cap = circ(rg, 103, -131, 5, 'ln fd', {});
  const wells = [circ(rg, -62, 6, 38, 'l2', {}), circ(rg, 62, 6, 38, 'l2', {})];
  const sw = [-34, 0, 34].map(x => path(rg, `M${x - 8} -46 H${x + 8}`, 'l2'));
  const sticks = [circ(rg, -62, 6, 14, 'ln', {}), circ(rg, 62, 6, 14, 'ln', {})]; sticks.forEach(c => c.setAttribute('fill', '#e3e5ea'));
  const lab = chip(g, 270, 640, 'deine funke');
  const rings = [0, 1, 2].map(() => path(g, 'M0 0', 'l2', {}));
  const dg = [0, 1, 2].map(i => el('path', {class: 'l2', fill: 'none'}, g));
  const tN = W('N1', 'Simulator'), tQ = W('N1', 'Quad');
  go(s.t0 + 0.1, s.t0 + 0.8, [270, 330], {arc: -30});
  fly(tN, be('N1') + 0.4, u => [270 + 30 * Math.sin(u * 7), 330 + 14 * Math.cos(u * 5)], E.io);
  dscale(s.t0, s.t0 + 0.6, 1.5);
  dfx(tQ, 'pop'); ev(s.t0 + 0.3, 'pop'); ev(tN, 'tick'); ev(tQ, 'tick');
  const stick = t => [[Math.sin(t * 2.3) * 16, Math.cos(t * 1.9) * 13], [Math.sin(t * 1.4 + 1) * 18, Math.cos(t * 2.7) * 12]];
  const sh = t => stick(t)[1];
  s.bank = t => sh(t)[0] * 1.2;
  return (t, lt) => {
    D(body, E.out(prog(lt, 0.05, 0.8))); D(ant, prog(lt, 0.5, 0.4)); O(cap, prog(lt, 0.8, 0.2));
    wells.forEach((w, i) => D(w, prog(lt, 0.4 + i * 0.1, 0.6))); sw.forEach((e, i) => D(e, prog(lt, 0.7 + i * 0.08, 0.3)));
    const st = stick(t); sticks.forEach((c, i) => { c.setAttribute('cx', (i ? 62 : -62) + st[i][0] * prog(lt, 0.7, 0.3)); c.setAttribute('cy', 6 + st[i][1] * prog(lt, 0.7, 0.3)); c.style.display = lt > 0.5 ? '' : 'none'; });
    O(lab, prog(lt, 0.6, 0.3));
    // Funkwellen von der Antenne zur Drohne
    const ax = 270 + 103 * 1.45, ay = 525 - 131 * 1.45;
    rings.forEach((r, i) => { const u = ((t * 0.9 + i / 3) % 1); const rad = 30 + 130 * u; const a0 = -2.2, a1 = -0.9;
      r.setAttribute('d', `M${(ax + rad * Math.cos(a0 + 0.2)).toFixed(1)} ${(ay + rad * Math.sin(a0 + 0.2)).toFixed(1)} A${rad.toFixed(1)} ${rad.toFixed(1)} 0 0 1 ${(ax + rad * Math.cos(a1)).toFixed(1)} ${(ay + rad * Math.sin(a1)).toFixed(1)}`);
      r.removeAttribute('pathLength'); r.style.display = prog(lt, 0.8, 0.3) > 0 ? '' : 'none'; r.setAttribute('opacity', (0.7 * (1 - u) * prog(lt, 0.8, 0.4)).toFixed(3)); });
  };
}});

function curveGraph(parent, x, y, w, h, label, fn, bothSides) {
  const g = G(parent); const gl = G(g, {class: 'glow'});
  const card = rect(gl, x, y, w, h, 18, 'l2', {}); const cf = rect(g, x, y, w, h, 18, 'fs', {}); cf.style.display = '';
  const lb = txt(g, x + 16, y + 28, label, 'mono', 14, 'start');
  const gx0 = x + 24, gx1 = x + w - 24, gy0 = y + h - 22, gy1 = y + 48;
  const ax1 = line(g, gx0, gy0, gx1, gy0, 'l3'), ax2 = bothSides ? line(g, (gx0 + gx1) / 2, gy0 + 4, (gx0 + gx1) / 2, gy1 - 2, 'l3') : line(g, gx0, gy0, gx0, gy1, 'l3');
  let d = ''; const n = 40;
  for (let i = 0; i <= n; i++) { const u = i / n; const v = fn(u); const px = bothSides ? lerp(gx0, gx1, u) : lerp(gx0, gx1, u); const py = lerp(gy0 - (bothSides ? (gy0 - gy1) / 2 : 0), gy1 + (bothSides ? (gy0 - gy1) / 2 : 0) * 0, 0) ; d += (i ? ' L' : 'M') + px.toFixed(1) + ' ' + (bothSides ? lerp(gy0 - 0, gy1, 0) : 0); }
  // Kurve sauber neu berechnen
  d = '';
  for (let i = 0; i <= n; i++) {
    const u = i / n; const px = lerp(gx0, gx1, u);
    const py = bothSides ? lerp(gy0, gy1, (fn(u * 2 - 1) + 1) / 2) : lerp(gy0, gy1, fn(u));
    d += (i ? ' L' : 'M') + px.toFixed(1) + ' ' + py.toFixed(1);
  }
  const cv = path(gl, d, 'ln', {}); cv.style.strokeWidth = 3;
  const dot = circ(g, 0, 0, 6.5, 'acs', {}); dot.setAttribute('fill', '#ff6a2b'); dot.style.fill = '#ff6a2b';
  const pos = u => [lerp(gx0, gx1, u), bothSides ? lerp(gy0, gy1, (fn(u * 2 - 1) + 1) / 2) : lerp(gy0, gy1, fn(u))];
  return {g, card, cf, lb, ax1, ax2, cv, dot, pos};
}
scene({id: 'werte', b0: 'N2', b1: 'N2', title: ['DEIN QUAD', 'DEINE WERTE'], init(g, s) {
  const rates = curveGraph(g, 40, 250, 220, 190, 'RATES', v => 0.28 * v + 0.72 * v * v * v, true);
  const gas = curveGraph(g, 280, 250, 220, 190, 'GASKURVE', v => 0.55 * v + 0.45 * v * v * v, false);
  const pidg = G(g); const gl = G(pidg, {class: 'glow'});
  rect(gl, 40, 460, 460, 170, 18, 'l2', {}); const pf = rect(pidg, 40, 460, 460, 170, 18, 'fs', {}); pf.style.display = '';
  const pl = txt(pidg, 56, 488, 'PIDs', 'mono', 14, 'start');
  const rows = ['P', 'I', 'D'].map((n, i) => { const y = 524 + i * 38; txt(pidg, 66, y + 5, n, 'mono', 16);
    const tr = line(pidg, 92, y, 470, y, 'l2'); const kn = circ(pidg, 0, y, 9, 'ln', {}); kn.setAttribute('fill', '#e3e5ea'); kn.style.fill = '#e3e5ea';
    const fl = line(pidg, 92, y, 92, y, 'ln'); fl.style.strokeWidth = 3.4; return {y, tr, kn, fl}; });
  const tR = W('N2', 'Rates'), tP = W('N2', 'PIDs'), tG = W('N2', 'Gaskurve'), tB = W('N2', 'Betaflight');
  const sec = {r: tR - 0.1, p: tP - 0.1, g: tG - 0.1};
  go(s.t0 + 0.05, tR, [150, 470], {arc: 20}); go(tR, tR + 0.4, [150, 460]);
  go(tP, tP + 0.6, [270, 650], {arc: 20}); go(tG, tG + 0.6, [390, 470], {arc: -30});
  go(tB, tB + 0.6, [270, 690], {arc: 40});
  ev(sec.r, 'pop'); ev(sec.p, 'pop'); ev(sec.g, 'pop'); ev(tB, 'chime', 0.5);
  const vals = [[0.7, 0.35, 0.5], [0.45, 0.8, 0.3], [0.55, 0.3, 0.7]];
  const secs = [[rates, sec.r], [gas, sec.g]];
  return (t, lt) => {
    secs.forEach(([c, ts]) => { const a = E.out(prog(t, ts, 0.5)); const act = prog(t, ts, 0.3);
      D(c.card, a); O(c.cf, a); O(c.lb, act); D(c.ax1, act); D(c.ax2, act); D(c.cv, E.out(prog(t, ts + 0.15, 0.8)));
      const u = (Math.sin((t - ts) * 1.6) + 1) / 2; const p = c.pos(u); c.dot.setAttribute('cx', p[0]); c.dot.setAttribute('cy', p[1]); O(c.dot, prog(t, ts + 0.8, 0.3)); });
    const pa = prog(t, sec.p, 0.4); pidg.setAttribute('opacity', pa.toFixed(3)); pidg.style.display = pa > 0 ? '' : 'none';
    rows.forEach((r, i) => { const k = spring(t, sec.p + 0.3 + i * 0.12, 12, 0.6); const w = vals[i][0] + (vals[i][1] - vals[i][0]) * 0; const v = 0.15 + 0.7 * (vals[i][0] * (1 - k) * 0 + (0.5 + 0.35 * Math.sin((t - sec.p) * (1.1 + i * 0.4) + i * 2)) * k);
      const x = 92 + 378 * v; r.kn.setAttribute('cx', x); r.fl.setAttribute('x2', x); });
  };
}});

scene({id: 'import', b0: 'N3', b1: 'N3', title: ['DEIN SETUP', 'PER EINFÜGEN'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const cl = rect(gl, 130, 252, 280, 150, 18, 'ln'); const clf = rect(g, 130, 252, 280, 150, 18, 'fs', {}); clf.style.display = '';
  const clip = rect(g, 240, 242, 60, 20, 8, 'ln fd', {});
  const bars = [0, 1, 2, 3].map(i => { const e = line(g, 156, 292 + i * 26, 156 + [200, 150, 220, 110][i], 292 + i * 26, 'l2', {}); e.style.strokeWidth = 3.2; return e; });
  const arrow = path(g, 'M270 412 V470 M252 452 L270 472 L288 452', 'ln'); arrow.style.stroke = '#ff6a2b';
  const tag = chip(g, 270, 440, 'einfügen'); 
  const panel = G(g); const pgl = G(panel, {class: 'glow'}); rect(pgl, 100, 490, 340, 150, 18, 'ln', {}); const pf = rect(panel, 100, 490, 340, 150, 18, 'fs', {}); pf.style.display = '';
  const rows = [0, 1, 2].map(i => { const y = 530 + i * 38; const tr = line(panel, 130, y, 410, y, 'l2'); const kn = circ(panel, 0, y, 9, 'ln', {}); kn.style.fill = '#e3e5ea'; return {y, kn}; });
  const ok = G(g); const okc = circ(ok, 0, 0, 22, 'ln fd', {}); const okk = checkIcon(ok, 'ln'); okk.style.stroke = '#ff6a2b';
  const okl = chip(g, 270, 672, 'importiert');
  const tE = W('N3', 'importierst'), tF = W('N3', 'Einfügen');
  go(s.t0 + 0.1, s.t0 + 0.7, [440, 330], {arc: -30}); go(tE, tE + 0.5, [400, 440], {arc: 20}); go(tF, tF + 0.7, [440, 560], {arc: 30});
  ev(s.t0 + 0.3, 'pop'); ev(tE, 'tick'); ev(tF + 0.5, 'chime', 0.6);
  const from = [0.2, 0.8, 0.35], to = [0.7, 0.4, 0.85];
  return (t, lt) => {
    D(cl, E.out(prog(lt, 0.05, 0.6))); O(clf, prog(lt, 0.3, 0.3)); O(clip, prog(lt, 0.4, 0.3));
    bars.forEach((b, i) => D(b, prog(t, s.t0 + 0.5 + i * 0.12, 0.4))); D(arrow, prog(t, tE, 0.5)); O(tag, prog(t, tE + 0.2, 0.3));
    const pa = prog(t, tE + 0.1, 0.4); panel.setAttribute('opacity', pa.toFixed(3)); panel.style.display = pa > 0 ? '' : 'none';
    rows.forEach((r, i) => { const k = spring(t, tF + i * 0.1, 11, 0.55); const v = lerp(from[i], to[i], clamp(k, -0.2, 1.3)); r.kn.setAttribute('cx', 130 + 280 * v); });
    const ks = spring(t, tF + 0.45, 14, 0.5); T(ok, 400, 470, ks); O(okl, prog(t, tF + 0.5, 0.3));
    arrow.style.opacity = 1 - 0.7 * prog(t, tF, 0.4);
  };
}});

scene({id: 'nacht', b0: 'N4', b1: 'N4', title: ['TAG UND NACHT', 'KOBLENZ LEUCHTET'], init(g, s) {
  const cp = el('clipPath', {id: 'horizon'}, el('defs', {}, g)); el('rect', {x: 0, y: 200, width: 540, height: 400}, cp);
  const sky = G(g); sky.setAttribute('clip-path', 'url(#horizon)');
  const sunG = G(sky, {class: 'glow'}); const sun = circ(sunG, 0, 0, 40, 'ln', {}); const rays = [];
  for (let i = 0; i < 12; i++) { const a = i * Math.PI / 6; rays.push(line(sunG, Math.cos(a) * 52, Math.sin(a) * 52, Math.cos(a) * 66, Math.sin(a) * 66, 'l2', {})); }
  const moonG = G(sky, {class: 'glow'}); const moon = path(moonG, 'M12 -40 A40 40 0 1 0 12 40 A32 32 0 1 1 12 -40 Z', 'ln', {}); moon.style.fill = 'rgba(255,255,255,.12)';
  const stars = []; const r = seeded(5); for (let i = 0; i < 16; i++) stars.push({x: 70 + r() * 400, y: 250 + r() * 150, p: r() * 6, el: circ(sky, 0, 0, 1.6 + r() * 1.2, 'ln', {})});
  stars.forEach(s2 => { s2.el.style.fill = '#fff'; s2.el.style.stroke = 'none'; });
  const sk = skyline(g, 58, 600, 1, true);
  const grd = line(g, 40, 600, 500, 600, 'l2');
  const tU = W('N4', 'untergeht'), tL = W('N4', 'leuchten');
  go(s.t0 + 0.1, s.t0 + 0.8, [150, 290], {arc: -20}); fly(tU - 0.5, be('N4') + 0.2, u => [lerp(150, 400, u), 290 + 40 * Math.sin(u * 5) - 20 * u], E.io);
  const rw = seeded(9); const wt = []; sk.bl.forEach(b => b.wins.forEach(w => wt.push(w)));
  const lit = wt.map(w => tL - 0.9 + rw() * 1.5);
  ev(s.t0 + 0.3, 'pop'); ev(tU, 'sweep'); ev(tL - 0.3, 'sparkle');
  return (t, lt) => {
    sk.bl.forEach((b, i) => D(b.p, E.out(prog(lt, 0.05 + i * 0.05, 0.5)))); D(sk.river, prog(lt, 0.5, 0.5)); D(grd, prog(lt, 0.2, 0.5));
    const u = E.io(prog(t, W('N4', 'Sonne') - 0.1, 1.4));
    T(sunG, 160 + 40 * u, lerp(330, 640, u), 1); sunG.setAttribute('opacity', lerp(1, 0.6, u));
    rays.forEach((e, i) => e.setAttribute('transform', `rotate(${(t * 12).toFixed(1)})`));
    const mu = E.io(prog(t, tU + 0.1, 1.5)); T(moonG, 395, lerp(660, 330, mu), 1);
    stars.forEach(st => { const a = prog(t, tU + 0.3, 1.0) * (0.35 + 0.65 * (0.5 + 0.5 * Math.sin(t * 2.2 + st.p))); st.el.setAttribute('cx', st.x); st.el.setAttribute('cy', st.y); st.el.setAttribute('opacity', a.toFixed(3)); });
    let i = 0; sk.bl.forEach(b => b.wins.forEach(w => { const k = clamp((t - lit[i]) / 0.25); i++;
      w.style.fill = `rgba(255,${Math.round(lerp(255, 206, k))},${Math.round(lerp(255, 140, k))},${(0.9 * k).toFixed(2)})`; w.style.stroke = k > 0 ? `rgba(255,214,150,${(0.4 + 0.6 * k).toFixed(2)})` : ''; w.style.filter = k > 0.5 ? 'drop-shadow(0 0 4px rgba(255,190,110,.9))' : ''; }));
    bloomNight = prog(t, tL - 0.9, 1.5);
  };
}});
let bloomNight = 0;

scene({id: 'neu', b0: 'N5a', b1: 'N5b', title: ['DIE SCHLEIFE', 'STARTET NEU'], init(g, s) {
  const tk = makeTrack(g); tk.g.setAttribute('class', 'glow');
  const t0 = s.t0; const tQ = W('N5b', 'Welche'), tStadt = W('N5b', 'Stadt');
  const gg = G(g, {class: 'glow'}); const mini = G(gg); T(mini, tk.gates[0].p[0] - 6, tk.gates[0].p[1] + tk.dy - 78, 1);
  const gl = circ(mini, 0, 0, 30, 'ln', {}); const gl2 = ell(mini, 0, 0, 30, 6, 'l2', {}); const gl3 = ell(mini, 0, 0, 12, 30, 'l2', {}); const gl4 = ell(mini, 0, 14, 28, 5, 'l2', {});
  const q = G(g, {class: 'glow'}); const qm = questionMark(q, 70);
  const pins = [[-70, 20], [60, 30], [-30, -40]].map(p => pinIcon(gg, 'l2'));
  const f0 = tk.frs[2];
  go(t0 + 0.1, t0 + 0.7, ptAt(tk.pts, f0), {arc: 30});
  const ta = t0 + 0.7, tb = tQ - 0.1;
  fly(ta, tb, u => ptAt(tk.pts, f0 + (1.0 - f0 + tk.frs[0]) * u), E.io);   // von Tor 3 ueber Tor 4 zurueck durch Tor 1
  const tg1 = ta + (tb - ta) * 0.97;
  ev(t0 + 0.3, 'pop'); ev(tb, 'chime', 0.6); ev(tQ + 0.2, 'pop');
  go(tb, be('N5b') + 0.3, [tk.gates[0].p[0] + 60, tk.gates[0].p[1] + tk.dy + 50], {arc: -20});
  const flashT = [ta + 0.05, ta + (tb - ta) * 0.55, tb];
  return (t, lt) => {
    D(tk.tr, E.out(prog(lt, 0.05, 0.6))); O(tk.dashes, prog(lt, 0.2, 0.5)); O(tk.halo, 1);
    tk.gates.forEach((gt, i) => { T(gt.gg, gt.p[0], gt.p[1], 1); O(gt.lb, 1); gt.badge.setAttribute('opacity', 1);
      const hot = i === 0 && t > tb - 0.15 ? 1 - clamp((t - tb) / 1.2) * 0.5 : i === 3 && t < tb ? 1 : 0; gt.bar.style.stroke = hot ? '#ff6a2b' : ''; });
    // Tor 1 Pulsring
    const k = spring(t, tb, 13, 0.55);
    T(mini, tk.gates[0].p[0] - 6, tk.gates[0].p[1] + tk.dy - 76, k * 1.0);
    D(gl, 1); gl2.setAttribute('transform', `rotate(${(t * 20) % 360})`);
    T(q, tk.gates[0].p[0] + 62, tk.gates[0].p[1] + tk.dy - 52, spring(t, tQ, 12, 0.45), 8);
    pins.forEach((p, i) => { const sp = spring(t, tStadt + i * 0.12, 14, 0.5); T(p, 270 + [-110, 120, 20][i], 400 + [30, 60, -60][i] + (i === 2 ? 40 : 0), sp * 0.9); });
    const dm = 1 - 0.55 * prog(t, tQ, 0.5); tk.g.setAttribute('opacity', dm.toFixed(3));
  };
}});

scene({id: 'ende1', b0: 'S1', b1: 'S2', title: ['FPV KOBLENZ', 'DAS ERGEBNIS'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const card = rect(gl, 100, 256, 340, 388, 26, 'ln'); const cf = rect(g, 100, 256, 340, 388, 26, 'fs', {}); cf.style.display = '';
  const hd = txt(g, 270, 304, 'FPV KOBLENZ', 'mont', 25); const hl = line(g, 140, 322, 400, 322, 'l3');
  const items = [['Echte', 'ECHTE KARTE'], ['deine', 'DEINE FUNKE'], ['Tag', 'TAG UND NACHT'], ['dein', 'DEIN SETUP']].map((it, i) => {
    const y = 372 + i * 54; const gr = G(g); const c = circ(G(gr, {class: 'glow'}), 140, y, 15, 'ln', {}); const ck = G(gr); T(ck, 140, y, 1); const kk = checkIcon(ck, 'ln'); kk.style.stroke = '#ff6a2b';
    const lb = txt(gr, 172, y + 8, it[1], 'mont', 21, 'start');
    return {gr, c, kk, lb, t: W('S1', it[0], -0.05)}; });
  const btn = G(g); const bglow = G(btn, {class: 'glow'}); rect(bglow, 128, 568, 284, 54, 27, 'ln', {}); const bf = rect(btn, 128, 568, 284, 54, 27, 'fw', {}); bf.style.fill = '#e9eaee';
  const b1 = txt(btn, 270, 590, 'GEBAUT VON EINER KI,', 'mont', 14); b1.style.fill = '#0d0e11'; const b2 = txt(btn, 270, 608, 'GEFLOGEN VON DIR.', 'mont', 14); b2.style.fill = '#0d0e11';
  const src = txt(g, 270, 668, 'Daten: LVermGeo RLP, OpenStreetMap', 'mono', 12);
  const tS2 = B.S2.start;
  go(s.t0 + 0.1, s.t0 + 0.8, [470, 340], {arc: -30});
  items.forEach((it, i) => { go(it.t, it.t + 0.45, [470, 372 + i * 54], {arc: 10}); dfx(it.t + 0.4, 'pop'); ev(it.t + 0.15, 'pop'); });
  go(tS2 - 0.1, tS2 + 0.7, [440, 600], {arc: 20});
  ev(s.t0 + 0.2, 'pop'); ev(tS2, 'chime', 0.5);
  return (t, lt) => {
    D(card, E.out(prog(lt, 0.05, 0.8))); O(cf, prog(lt, 0.3, 0.4)); O(hd, prog(lt, 0.4, 0.4)); D(hl, prog(lt, 0.5, 0.5));
    items.forEach((it, i) => { const a = prog(lt, 0.5 + i * 0.1, 0.3); const on = spring(t, it.t, 14, 0.55);
      D(it.c, a); it.lb.setAttribute('opacity', 0.35 + 0.65 * clamp(on)); it.lb.style.display = a > 0 ? '' : 'none'; T(it.kk.parentNode, 140, 372 + i * 54, on); it.kk.style.display = on > 0 ? '' : 'none'; D(it.kk, clamp(on)); });
    const bk = spring(t, tS2 - 0.1, 12, 0.6); T(btn, 270, 595, 1, 0); btn.setAttribute('transform', `translate(270 595) scale(${Math.max(bk, 0.001).toFixed(3)}) translate(-270 -595)`);
    O(src, prog(t, tS2 + 0.6, 0.5)); src.style.opacity = 0.65 * prog(t, tS2 + 0.6, 0.5);
  };
}});

scene({id: 'ende2', b0: 'S3', b1: 'S3', title: ['SPEICHER DIR', 'DAS VIDEO'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const bm = path(gl, 'M215 270 H325 V570 L270 520 L215 570 Z', 'ln'); const bf = path(g, 'M215 270 H325 V570 L270 520 L215 570 Z', 'fs', {}); bf.style.display = '';
  const star = G(g, {class: 'glow'}); const plus = path(star, 'M-14 0 H14 M0 -14 V14', 'ln'); plus.style.stroke = '#ff6a2b';
  const sp = [0, 1, 2, 3, 4, 5].map(i => { const a = i * 1.047 + 0.3; return path(g, `M${Math.cos(a) * 34} ${Math.sin(a) * 34} L${Math.cos(a) * 50} ${Math.sin(a) * 50}`, 'l2', {}); });
  const src = txt(g, 270, 668, 'Daten: LVermGeo RLP, OpenStreetMap', 'mono', 12);
  go(s.t0 + 0.05, s.t0 + 0.8, [330, 252], {arc: -30});
  fly(s.t0 + 0.8, be('S3') + 0.9, u => [330 + 14 * Math.sin(u * 4), 252 - 12 * Math.sin(u * 6)], E.lin);
  ev(s.t0 + 0.3, 'pop'); ev(s.t0 + 0.7, 'chime', 0.8); dfx(s.t0 + 0.7, 'spin');
  return (t, lt) => {
    D(bm, E.out(prog(lt, 0.1, 0.8))); O(bf, prog(lt, 0.5, 0.4));
    const k = spring(t, s.t0 + 0.75, 13, 0.5); T(star, 270, 400, k * 1.2);
    sp.forEach((e, i) => { const u = prog(t, s.t0 + 0.8, 0.6); e.setAttribute('transform', `translate(270 400)`); e.setAttribute('opacity', (u > 0 && u < 1 ? 1 - u : 0).toFixed(3)); e.style.transform = ''; D(e, E.out(u)); });
    src.style.opacity = 0.65;
  };
}});
