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
  dscale(s.t0, s.t0 + 0.6, 1.15);
  cues('funke', [{t: W('N1', 'Doch'), at: [270, 396], el: body, w: ['N1', 'Doch'], dep: s.t0},
                 {t: tQ, at: [462, 338], el: cap, w: ['N1', 'Quad'], arc: -30}], {start: s.t0, end: be('N1') + 0.3});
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
  cues('neu', [{t: tStadt, at: [280, 522], box: [150, 395, 260, 90], w: ['N5b', 'Stadt']}], {start: tb, end: be('N5b') + 0.3});
  CHECKS.push({id: 'neu#welche', scene: 'neu', t: tQ, tc: tQ + 0.1, el: tk.gates[0].gg, w: ['N5b', 'Welche']});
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


