// ===== Szenen 1: Hook, Schleife, Einsatz, grosse Frage =====
scene({id: 'hook1', b0: 'H1', b1: 'H2', title: ['STELL DIR VOR', 'DEINE STADT'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const globe = G(gl); T(globe, 270, 342);
  const rim = circ(globe, 0, 0, 86, 'ln');
  const lats = [-56, -28, 0, 28, 56].map(a => { const r = 86 * Math.cos(a * Math.PI / 180), y = 86 * Math.sin(a * Math.PI / 180); return ell(globe, 0, y, r, r * 0.2, 'l2'); });
  const mer = [0, 1, 2, 3].map(() => ell(globe, 0, 0, 40, 86, 'l2'));
  const sk = skyline(gl, 58, 596, 1, true);
  const check = G(g); const chk = G(check); circ(chk, 0, 0, 17, 'ln fd', {}); const ck = checkIcon(chk);
  const tDurch = W('H1', 'durch'), tStadt = W('H1', 'Stadt'), tHeil = W('H2', 'heil');
  const orb = a => [270 + 150 * Math.cos(a), 336 + 60 * Math.sin(a)], a0 = -0.5;
  go(0.05, 0.85, orb(a0), {from: [640, 170], arc: -50});
  fly(0.85, tDurch + 0.1, u => orb(a0 + u * 2 * Math.PI), E.io);
  go(tDurch + 0.1, tDurch + 0.7, [110, 520], {arc: 40});
  const t1 = be('H2') - 0.1;
  fly(tDurch + 0.7, t1, u => [110 + u * 330, 520 + 36 * Math.sin(u * Math.PI * 3.5)], E.io);
  go(t1, t1 + 0.5, [420, 470], {arc: -25});
  dfx(tHeil - 0.15, 'spin'); dfx(tHeil + 0.05, 'pop');
  ev(0.6, 'pop'); ev(tStadt, 'pop', 0.6); ev(tHeil, 'tick');
  return (t, lt) => {
    D(rim, E.out(prog(lt, 0.2, 1.1)));
    lats.forEach((e, i) => D(e, prog(lt, 0.3 + i * 0.09, 0.9)));
    mer.forEach((e, i) => { const a = lt * 0.55 + i * Math.PI / 4; e.setAttribute('rx', (86 * Math.abs(Math.cos(a)) + 0.4).toFixed(2)); D(e, prog(lt, 0.45 + i * 0.09, 0.9)); });
    const dim = lerp(1, 0.28, E.io(prog(t, tDurch, 0.5)));
    globe.setAttribute('opacity', dim.toFixed(3));
    sk.bl.forEach((b, i) => { D(b.p, E.out(prog(lt, 1.0 + i * 0.14, 0.7))); b.wins.forEach(w => O(w, prog(lt, 1.7 + i * 0.1, 0.4))); });
    D(sk.river, prog(lt, 2.3, 1.2)); sk.river.style.opacity = 0.7;
    sk.g.setAttribute('opacity', (lerp(0.55, 1, E.io(prog(t, tDurch, 0.5)))).toFixed(3));
    const k = spring(t, tHeil, 16, 0.5);
    T(check, 410, 424, k); D(ck, prog(t, tHeil + 0.1, 0.35));
  };
}});

scene({id: 'hook2', b0: 'H3', b1: 'H3', title: ['DER WUNSCH', 'EINES PILOTEN'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const bub = rect(gl, 156, 258, 228, 138, 52, 'ln');
  const d1 = circ(gl, 246, 420, 8, 'l2', {}), d2 = circ(gl, 236, 442, 5, 'l2', {});
  const sk = skyline(gl, 176, 372, 0.44, false);
  const pg = G(gl); const pl = pilot(pg); T(pg, 270, 508, 1.3);
  const lab = chip(g, 270, 640, 'fpv-pilot');
  const tP = W('H3', 'FPV'), tM = W('H3', 'mir');
  go(s.t0 + 0.2, tP, [420, 520], {from: dend(), arc: 20});
  go(tP, tP + 0.7, [330, 330], {arc: -40});
  go(tM, tM + 0.6, [300, 556], {arc: 30});
  ev(s.t0 + 0.3, 'pop'); ev(tP, 'pop');
  return (t, lt) => {
    pl.parts.forEach((p, i) => D(p, prog(lt, 0.15 + i * 0.1, 0.7)));
    pl.g.querySelectorAll('rect').forEach(r => O(r, prog(lt, 0.5, 0.4)));
    T(pg, 270, 508, 1.3 * (0.94 + 0.06 * E.out(prog(lt, 0, 0.6))));
    D(bub, E.out(prog(lt, 0.3, 0.8))); O(d1, spring(t, s.t0 + 0.6, 14, 0.6)); O(d2, spring(t, s.t0 + 0.7, 14, 0.6));
    sk.bl.forEach((b, i) => D(b.p, E.out(prog(lt, 0.8 + i * 0.07, 0.5)))); D(sk.river, prog(lt, 1.3, 0.6));
    O(lab, prog(lt, 0.7, 0.4));
  };
}});

scene({id: 'loop', b0: 'L1', b1: 'L1', title: ['VIER TORE', 'EINE SCHLEIFE'], init(g, s) {
  const tk = makeTrack(g);
  const gl = tk.g; gl.setAttribute('class', 'glow');
  const t0 = s.t0;
  const tw = [W('L1', 'vier') - 0.3, 0, 0, 0];
  // Drohne fliegt eine Runde durch die Tore
  const f0 = 0.0;
  go(t0 + 0.1, t0 + 0.85, ptAt(tk.pts, f0), {arc: 40});
  const tl0 = t0 + 0.85, tl1 = be('L1') + 0.55;
  fly(tl0, tl1, u => ptAt(tk.pts, f0 + u), E.io);
  tk.frs.forEach((fr, i) => { const tg = tl0 + (tl1 - tl0) * E.io(((fr - f0) + 1) % 1); tw[i] = tg; ev(tg, 'tick'); });
  ev(t0 + 0.3, 'pop');
  return (t, lt) => {
    D(tk.tr, E.out(prog(lt, 0.1, 1.0))); O(tk.dashes, prog(lt, 0.5, 0.6)); O(tk.halo, prog(lt, 0.2, 0.5));
    tk.gates.forEach((gt, i) => {
      const k = spring(t, t0 + 0.55 + i * 0.16, 16, 0.5); T(gt.gg, gt.p[0], gt.p[1], k); gt.badge.setAttribute('opacity', clamp(k));
      const flash = 1 - clamp((t - tw[i]) / 0.5); const on = t > tw[i] ? 1 : 0;
      gt.bar.style.stroke = on ? `rgb(${Math.round(lerp(227, 255, flash))},${Math.round(lerp(229, 106, flash))},${Math.round(lerp(234, 43, flash))})` : '';
      O(gt.lb, prog(t, t0 + 0.75 + i * 0.16, 0.3));
    });
  };
}});

scene({id: 'einsatz1', b0: 'E1', b1: 'E1', title: ['SCHRITT 1', 'DER EINSATZ'], init(g, s) {
  const cone = path(g, 'M262 250 L278 250 L400 590 L140 590 Z', 'fs', {}); cone.style.display = '';
  const grad = el('linearGradient', {id: 'cg', x1: 0, y1: 0, x2: 0, y2: 1}, el('defs', {}, g));
  el('stop', {offset: 0, 'stop-color': '#fff', 'stop-opacity': 0.30}, grad); el('stop', {offset: 1, 'stop-color': '#fff', 'stop-opacity': 0.03}, grad);
  cone.setAttribute('fill', 'url(#cg)');
  const lamp = G(g); ell(lamp, 270, 246, 34, 9, 'ln', {}); line(lamp, 270, 200, 270, 237, 'l2');
  const floor = ell(g, 270, 592, 132, 22, 'l2');
  const gl = G(g, {class: 'glow'});
  const pg = G(gl); const pl = pilot(pg); T(pg, 270, 500, 1.35);
  const pinG = G(g, {class: 'glow'}); const pn = pinIcon(pinG);
  const lab = chip(g, 270, 640, 'der pilot');
  const meL = chip(g, 420, 430, 'ich: claude, ki');
  const tI = W('E1', 'Ich');
  go(s.t0, s.t0 + 0.6, [415, 508], {arc: -40});
  dfx(W('E1', 'bin') - 0.05, 'pop'); dfx(W('E1', 'KI'), 'spin');
  ev(s.t0 + 0.3, 'pop'); ev(W('E1', 'bin'), 'pop', 0.7);
  return (t, lt) => {
    O(cone, E.out(prog(lt, 0.1, 0.6))); O(lamp, prog(lt, 0, 0.4)); D(floor, prog(lt, 0.2, 0.7));
    pl.parts.forEach((p, i) => D(p, prog(lt, 0.2 + i * 0.08, 0.6))); pl.g.querySelectorAll('rect').forEach(r => O(r, prog(lt, 0.5, 0.4)));
    const pk = spring(t, s.t0 + 0.7, 14, 0.5); T(pinG, 270, 395 - 6 * Math.sin(t * 3), pk * 1.0);
    O(lab, prog(lt, 0.6, 0.3)); O(meL, prog(t, tI + 0.2, 0.3));
  };
}});

scene({id: 'auftrag', b0: 'E2', b1: 'E2', title: ['DER AUFTRAG', 'AN MICH'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const card = rect(gl, 105, 262, 330, 312, 24, 'ln'); const cf = rect(g, 105, 262, 330, 312, 24, 'fs', {}); cf.style.display = '';
  const hd = txt(g, 135, 303, 'auftrag', 'mono', 15, 'start');
  const hl = line(g, 135, 322, 405, 322, 'l3');
  const lines = ['EIN SIMULATOR,', 'IN DEM MAN', 'KOBLENZ', 'WIEDERERKENNT.'];
  const tx = lines.map((l, i) => txt(g, 135, 374 + i * 44, '', 'mont', 26, 'start'));
  const cur = rect(g, 0, 0, 12, 26, 2, 'fw', {}); cur.style.display = '';
  const total = lines.join('').length;
  const a = B.E2.start, b = B.E2.end - 0.1;
  go(s.t0 + 0.1, s.t0 + 0.8, [430, 600], {arc: 30}); go(a + 1.2, a + 2.0, [395, 400], {arc: 30});
  ev(s.t0 + 0.3, 'pop');
  const ws = B.E2.words; lines.forEach((l, i) => ev(ws[[0, 3, 5, 7][i]].s, 'tick', 0.5));
  return (t, lt) => {
    D(card, E.out(prog(lt, 0.05, 0.7))); O(cf, prog(lt, 0.3, 0.4)); O(hd, prog(lt, 0.5, 0.3)); D(hl, prog(lt, 0.5, 0.5));
    const n = Math.round(total * E.lin(prog(t, a - 0.1, b - a)));
    let left = n, last = [135, 374];
    lines.forEach((l, i) => {
      const k = Math.min(left, l.length); left -= k; tx[i].textContent = l.slice(0, k);
      if (k > 0) { const w = tx[i].getComputedTextLength(); last = [135 + w + 4, 374 + i * 44 - 22]; }
    });
    cur.setAttribute('x', last[0]); cur.setAttribute('y', last[1]);
    O(cur, prog(lt, 0.7, 0.2) * (Math.floor(t * 2.4) % 2 === 0 || n < total ? 1 : 0));
  };
}});

scene({id: 'einsatz3', b0: 'E3', b1: 'E3', title: ['DER EINSATZ', '3 DINGE'], init(g, s) {
  const rows = [['DER PILOT', 'eine figur zum mitfiebern', 0], ['SEINE STADT', 'es steht etwas auf dem spiel', W('E3', 'Stadt') - 0.1],
                ['NULL BUDGET', 'der druck', W('E3', 'Budget') - 0.15]];
  const ys = [320, 440, 560];
  const R = rows.map((r, i) => {
    const gr = G(g); const gl = G(gr, {class: 'glow'});
    const c = circ(gl, 88, ys[i], 28, 'ln', {}); const ic = circ(gl, 88, ys[i], 36, 'l3', {});
    ic.setAttribute('stroke-dasharray', '3 6'); ic.style.strokeDasharray = '3 6';
    const num = txt(gr, 88, ys[i] + 9, String(i + 1), 'mont', 26);
    const lb = txt(gr, 140, ys[i] - 2, r[0], 'mont', 27, 'start');
    const cp = txt(gr, 140, ys[i] + 26, r[1], 'mono', 14, 'start');
    return {gr, c, ic, num, lb, cp, t: Math.max(r[2], s.t0 + 0.2 + i * 0.0)};
  });
  R[0].t = s.t0 + 0.25;
  go(s.t0, s.t0 + 0.6, [450, ys[0]], {arc: -30});
  go(R[1].t, R[1].t + 0.6, [450, ys[1]], {arc: 25}); go(R[2].t, R[2].t + 0.6, [450, ys[2]], {arc: 25});
  R.forEach((r, i) => { dfx(r.t + 0.5, 'pop'); ev(r.t, 'pop'); });
  return (t, lt) => {
    R.forEach((r, i) => {
      const a = E.out(prog(t, r.t, 0.5)); const act = t >= r.t && (i === 2 || t < R[i + 1].t) ? 1 : 0;
      const nxt = i < 2 ? R[i + 1].t : 1e9;
      const dimv = t < r.t ? 0 : t < nxt ? 1 : 0.4;
      D(r.c, a); O(r.ic, a * (dimv > 0.5 ? 1 : 0.3)); r.gr.setAttribute('opacity', (dimv * (t >= r.t ? 1 : 0)).toFixed(3));
      r.c.style.display = a > 0 ? '' : 'none';
    });
  };
}});

scene({id: 'frage', b0: 'Q1', b1: 'Q2', title: ['SCHRITT 2', 'DIE GROSSE FRAGE'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const ph = rect(gl, 118, 272, 168, 318, 28, 'ln'); const notch = rect(gl, 178, 284, 48, 8, 4, 'l2');
  const scr = rect(g, 130, 304, 144, 266, 12, 'l3');
  const mg = G(g);
  const streets = [path(mg, 'M130 352 H274', 'l2'), path(mg, 'M130 420 H274', 'l2'), path(mg, 'M130 490 H274', 'l2'), path(mg, 'M168 304 V570', 'l2'), path(mg, 'M232 304 V570', 'l2'), path(mg, 'M130 540 L274 330', 'l3')];
  const river = path(mg, 'M130 380 C170 410 200 340 274 400', 'ln'); river.style.strokeWidth = 3;
  const hs = [[140, 362, 20, 18], [180, 430, 24, 20], [244, 360, 20, 20], [140, 500, 22, 24], [244, 500, 22, 22], [190, 362, 30, 14]].map(h => rect(mg, h[0], h[1], h[2], h[3], 2, 'l2 fs', {}));
  const pin = pinIcon(g); const ring = ell(g, 202, 600, 120, 17, 'dash');
  const q = G(g, {class: 'glow'}); const qm = questionMark(q, 190);
  const lens = G(g, {class: 'glow'}); const lc = circ(lens, 0, 0, 34, 'ln fd', {}); lc.setAttribute('fill', 'rgba(255,255,255,.10)'); line(lens, 24, 24, 54, 54, 'ln'); const lensi = circ(lens, 0, 0, 25, 'l3', {});
  const tQ1 = s.t0, tAlt = W('Q1', 'Altstadt'), tErk = W('Q2', 'wirklich');
  go(s.t0 + 0.1, s.t0 + 0.8, [370, 560], {arc: 30});
  go(tAlt, tAlt + 0.7, [330, 330], {arc: -40});
  const lp = u => [lerp(150, 252, u), lerp(540, 360, u) + 14 * Math.sin(u * 6.28)];
  fly(tErk, be('Q2') + 0.2, u => { const p = lp(u); return [p[0] + 36, p[1] + 38]; }, E.io);
  ev(s.t0 + 0.3, 'pop'); ev(tAlt, 'tick'); ev(tErk, 'pop');
  return (t, lt) => {
    D(ph, E.out(prog(lt, 0.1, 0.8))); O(notch, prog(lt, 0.6, 0.3)); D(scr, prog(lt, 0.5, 0.6)); D(ring, prog(lt, 0.2, 0.9)); ring.style.opacity = 0.6;
    streets.forEach((e, i) => D(e, prog(lt, 0.9 + i * 0.12, 0.6))); D(river, prog(lt, 1.2, 0.7));
    hs.forEach((h, i) => O(h, prog(lt, 1.5 + i * 0.1, 0.3)));
    const pk = spring(t, tAlt + 0.2, 14, 0.5); T(pin, 202, 430 - 4 * Math.sin(t * 3), pk * 0.95);
    const qk = spring(t, s.t0 + 1.0, 12, 0.45) + 0.08 * Math.sin((t - s.t0) * 4) * prog(t, tErk, 0.5);
    T(q, 395, 395, 0.35 + 0.65 * qk + 0.1 * prog(t, tErk, 0.6), 8 * Math.sin((t - s.t0) * 2.4));
    const u = E.io(prog(t, tErk, be('Q2') + 0.2 - tErk)); const p = lp(u);
    T(lens, p[0], p[1], spring(t, tErk - 0.2, 14, 0.6));
  };
}});
