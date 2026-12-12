// ===== Szenen mit echten Ingame-Aufnahmen v2: Vollbild (Hochformat), Fenster fuer kleine Belege, Werkstatt-Kamerafahrt =====
useClip('hfs', 'S04', 1080, 1920, {p916: true, grade: 'day'});
useClip('blocks', 'S03', 980, 900, {p916: true, cy: 0.4, grade: 'day'});
useClip('city', 'S04', 980, 900, {p916: true, cy: 0.4, grade: 'day'});
useClip('bubble', 'S01', 880, 524, {p916: true, cy: 0.58, grade: 'day'});
useClip('gel', 'S02', 960, 860, {p916: true, cy: 0.4, grade: 'day'});
useClip('o1', 'S05', 1080, 1920, {p916: true, grade: 'day'});
useClip('o2', 'S06', 1080, 1920, {p916: true, grade: 'day'});
useClip('o3', 'S07', 1080, 1920, {p916: true, grade: 'day'});
useClip('whoop', 'S08', 1080, 1920, {p916: true, grade: 'day'});
useClip('free', 'S09', 1080, 1920, {p916: true, grade: 'day'});
// Werkstatt: Panel ab y=192 (Titel mit Modellname bleibt ausserhalb des Bildes), Kamerafahrt per cam
useClip('wr', 'Wr', 1040, 790, {cx: 0.5, cy: 0.5435, zoom: 1.367});
useClip('wp', 'Wp', 1040, 790, {cx: 0.5, cy: 0.5435, zoom: 1.367});
useClip('wi', 'Wi', 1040, 790, {cx: 0.5, cy: 0.5435, zoom: 1.367});
useClip('nt', 'S11t', 1080, 1920, {p916: true, grade: 'day'});
useClip('nn', 'S11n', 1080, 1920, {p916: true, grade: 'night'});
useClip('s12', 'S12', 1080, 1920, {p916: true, grade: 'night'});
useClip('s13', 'S13', 1080, 1920, {p916: true, grade: 'night'});
useClip('fin', 'S14', 1080, 1920, {p916: true, grade: 'night'});

function popRect(R, e) {                  // Fenster poppt aus 90 % auf, mittig
  const k = 0.9 + 0.1 * e, w = R.w * k, h = R.h * k;
  return [R.x + (R.w - w) / 2, R.y + (R.h - h) / 2, w, h];
}
function igPill(g, x, y, str) { const p = labelPill(g, x, y, str, 12); return p; }


// kleine Ortsangabe fuer Vollbild-Szenen (auf Video lesbar)
function fsPill(g, str) { return labelPill(g, 270, 668, str, 13); }
const push = (a, b, z0 = 1.0, z1 = 1.1, u = 0.5, v = 0.5) => camPath([[a, u, v, 1 / z0], [b, u, v, 1 / z1]]);

scene({id: 'hook1', b0: 'H1', b1: 'H2', title: ['STELL DIR VOR', 'DEINE STADT'], init(g, s) {
  const tHeil = W('H2', 'heil'), tD = W('H1', 'durch'), tEnd = s.t1;
  fullscreen({scene: s, tIn: -1, tOut: tEnd, fin: 0.01, fout: 0.3, whipOut: true,
    segs: [{use: 'hfs', t0: 0, map: ramp(0, 0.5, [[0, 0.55], [tHeil, 0.5], [tEnd, 0.45]]), cam: push(0, tEnd, 1.0, 1.14, 0.5, 0.52)}],
    dim: t => 0, text: t => 1});
  const pill = fsPill(g, 'ingame: koblenz, deutsches eck');
  dscale(0, 0.5, 0.85);
  go(0.05, 0.9, [486, 250], {from: [640, 170], arc: -50});
  fly(0.9, tHeil - 0.2, u => [486 + 8 * Math.sin(u * 5), 250 + 300 * E.io(u)], E.lin);
  const check = G(g); const chk = G(check); circ(chk, 0, 0, 17, 'ln fd', {}); const ck = checkIcon(chk);
  cues('hook1', [{t: tHeil, at: [492, 640], box: [423, 623, 34, 34], w: ['H2', 'heil'], dep: tHeil - 0.2}], {start: 0.9, end: s.t1});
  dfx(tHeil - 0.15, 'spin'); dfx(tHeil + 0.05, 'pop');
  ev(0.3, 'pop'); ev(tD, 'tick', 0.6); ev(tHeil, 'tick'); ev(tEnd - 0.2, 'whip');
  atmo(0.2, s.t1, 'wind', 0.8); atmo(1.0, s.t1, 'water', 0.7);
  return (t, lt) => {
    O(pill, prog(lt, 0.7, 0.4) * (1 - prog(t, tHeil - 0.5, 0.4)));
    const k = spring(t, tHeil, 16, 0.5); T(check, 440, 640, k); D(ck, prog(t, tHeil + 0.1, 0.35));
  };
}});

scene({id: 'hook2', b0: 'H3', b1: 'H3', title: ['DER WUNSCH', 'EINES PILOTEN'], init(g, s) {
  const R = {x: 50, y: 214, w: 440, h: 262, r: 46};
  const gl = G(g, {class: 'glow'});
  const d1 = circ(gl, 246, 494, 8, 'l2', {}), d2 = circ(gl, 236, 515, 5, 'l2', {});
  const cv = clipView(g, [{use: 'bubble', t0: 0.1, ss: 0.3, speed: 0.7}], R.r);
  const pg = G(gl); const pl = pilot(pg); T(pg, 270, 590, 1.12);
  const lab = chip(g, 270, 690, 'fpv-pilot');
  const per = rrPath(R.x, R.y, R.w, R.h, R.r, 22);
  const tP = W('H3', 'FPV'), tM = W('H3', 'mir');
  dscale(s.t0 - 0.2, s.t0 + 0.4, 1.0);
  cues('hook2', [{t: W('H3', 'Das'), at: [452, 246], box: [R.x, R.y, R.w, R.h], w: ['H3', 'Das'], dep: s.t0},
                 {t: tP, at: [372, 600], el: pg, w: ['H3', 'FPV']},
                 {t: tM, at: [452, 246], box: [R.x, R.y, R.w, R.h], w: ['H3', 'mir']}], {start: s.t0, end: s.t1});
  ev(s.t0 + 0.3, 'pop'); ev(tP, 'pop');
  atmo(s.t0 + 0.5, s.t1, 'prop_whoop', 0.8);
  return (t, lt) => {
    pl.parts.forEach((p, i) => D(p, prog(lt, 0.15 + i * 0.1, 0.7)));
    pl.g.querySelectorAll('rect').forEach(r => O(r, prog(lt, 0.5, 0.4)));
    T(pg, 270, 590, 1.12 * (0.94 + 0.06 * E.out(prog(lt, 0, 0.6))));
    O(d1, spring(t, s.t0 + 0.6, 14, 0.6)); O(d2, spring(t, s.t0 + 0.7, 14, 0.6));
    const e = E.out(prog(lt, 0.2, 0.6)); const r = popRect(R, e);
    cv.set(t, r[0], r[1], r[2], r[3], R.r, e, prog(lt, 0.2, 0.8)); O(lab, prog(lt, 0.7, 0.4));
  };
}});

scene({id: 'finte2', b0: 'F2', b1: 'F2', title: ['A ERWARTET', 'B BEKOMMEN'], init(g, s) {
  const ax = 95, bx = 285, cy0 = 300, cw = 160, ch = 232;
  const R = {x: 30, y: 226, w: 480, h: 430, r: 30};
  const gA = G(g); const gl = G(gA, {class: 'glow'});
  rect(gl, ax, cy0, cw, ch, 20, 'ln', {}); rect(gA, ax, cy0, cw, ch, 20, 'fs', {});
  txt(gA, ax + cw / 2, cy0 + 110, 'A', 'mont', 96); fakeCity(gA, ax + cw / 2, cy0 + 200, 0.95, 'dash');
  const gB = G(g); const bglow = G(gB, {class: 'glow'});
  const back = G(bglow); rect(back, bx, cy0, cw, ch, 20, 'ln'); rect(back, bx, cy0, cw, ch, 20, 'fs', {}); txt(back, bx + cw / 2, cy0 + 110, 'B', 'mont', 96);
  const front = G(bglow); const ff = rect(front, bx, cy0, cw, ch, 20, 'fw', {}); ff.style.filter = 'drop-shadow(0 0 16px rgba(255,255,255,.65))';
  mapFace(front, bx + cw / 2, cy0 + 100, 0.95);
  const lab = txt(front, bx + cw / 2, cy0 + 204, 'ECHT', 'mont', 26); lab.style.fill = '#0d0e11';
  const lab2 = txt(front, bx + cw / 2, cy0 + 224, 'amtlich vermessen', 'mono', 11); lab2.style.fill = '#2b2e35';
  const cv = clipView(g, [{use: 'gel', t0: s.t0 + 1.1, ss: 0.5, speed: 0.55}], R.r);
  const pill = igPill(g, R.x + R.w / 2, R.y + R.h - 26, 'gelände aus amtlichen daten');
  const per = rrPath(R.x, R.y, R.w, R.h, R.r, 22);
  const tFl = Math.max(s.t0 + 0.4, W('F2', 'bekommst') - 0.1), tG = Math.max(tFl + 0.7, W('F2', 'Vermessungsdaten') - 0.1);
  const dx0 = ax + cw / 2 + 20, dx1 = bx + cw / 2 - 10, dy = cy0 + 280;
  const pIn = u => { const p = ptAt(per, u); return [clamp(p[0], 58, 482), clamp(p[1], 250, 650)]; };   // Drohne bleibt voll im Bild
  const pl = cues('finte2', [{t: W('F2', 'bekommst'), at: [bx + cw / 2, cy0 + ch + 34], box: [bx, cy0, cw, ch], w: ['F2', 'bekommst'], dep: s.t0},
                 {t: W('F2', 'amtliche'), at: [bx + cw / 2, cy0 + ch + 34], box: [bx, cy0, cw, ch], w: ['F2', 'amtliche']},
                 {t: W('F2', 'Vermessungsdaten'), at: pIn(0.45), box: [R.x, R.y, R.w, R.h], w: ['F2', 'Vermessungsdaten']}], {start: s.t0});
  fly(pl[2].arr, s.t1 - 0.1, u => pIn(0.45 + u * 0.5), E.io);
  dfx(tFl + 0.7, 'pop'); ev(tFl + 0.3, 'chime'); ev(s.t0 + 0.1, 'tick', 0.5); ev(tG + 0.1, 'pop');
  return (t, lt) => {
    const f = prog(t, tFl, 0.55); const k = E.io(f);
    const sx = Math.abs(Math.cos(Math.PI * k)); const frontOn = k > 0.5;
    gB.setAttribute('transform', `translate(${bx + cw / 2} ${cy0 + ch / 2}) scale(${Math.max(sx, 0.001).toFixed(4)} ${(1 + 0.06 * Math.sin(Math.PI * k)).toFixed(3)}) translate(${-(bx + cw / 2)} ${-(cy0 + ch / 2)})`);
    back.style.display = frontOn ? 'none' : ''; front.style.display = frontOn ? '' : 'none';
    const grow = E.io(prog(t, tG, 0.6));
    gB.style.opacity = 1 - prog(t, tG, 0.35); gB.style.display = gB.style.opacity <= 0 ? 'none' : '';
    gA.setAttribute('opacity', (lerp(0.9, 0.26, E.io(prog(t, tFl - 0.1, 0.6))) * (1 - prog(t, tG, 0.4))).toFixed(3));
    // Fenster waechst aus der Karte B heraus
    const x = lerp(bx, R.x, grow), y = lerp(cy0, R.y, grow), w = lerp(cw, R.w, grow), h = lerp(ch, R.h, grow), r = lerp(20, R.r, grow);
    cv.set(t, x, y, w, h, r, prog(t, tG + 0.05, 0.3), 1);
    O(pill, prog(t, tG + 0.5, 0.4));
  };
}});

scene({id: 'haus', b0: 'F4', b1: 'F4', title: ['HAUS FÜR HAUS', 'AM ECHTEN PLATZ'], init(g, s) {
  const R = {x: 25, y: 226, w: 490, h: 450, r: 30};
  const tP = W('F4', 'echten') - 0.1, ss0 = 0.9, sp = 0.62;
  const cv = clipView(g, [{use: 'blocks', t0: s.t0 + 0.1, ss: ss0, speed: sp, cam: push(s.t0, s.t1, 1.0, 1.1)},
                          {use: 'city', t0: tP, ss: ss0 + (tP - (s.t0 + 0.1)) * sp, speed: sp, fade: 0.55, cam: push(s.t0, s.t1, 1.05, 1.12)}], R.r);
  const p1 = igPill(g, R.x + 70, R.y + R.h - 28, 'rohbau'), p2 = igPill(g, R.x + 70, R.y + R.h - 28, 'fertig');
  const per = rrPath(R.x, R.y, R.w, R.h, R.r, 22);
  const ph = cues('haus', [{t: W('F4', 'Haus'), at: [R.x + 70, R.y + R.h + 22], el: p1, w: ['F4', 'Haus'], dep: s.t0},
                 {t: W('F4', 'echten'), at: [R.x + R.w - 44, R.y + 36], box: [R.x, R.y, R.w, R.h], w: ['F4', 'echten']}], {start: s.t0});
  fly(ph[1].arr, s.t1 - 0.1, u => [R.x + R.w - 44 - 6 * Math.sin(u * 4), R.y + 36 + 330 * E.io(u)], E.lin);
  ev(s.t0 + 0.3, 'pop'); ev(tP + 0.1, 'chime', 0.5);
  atmo(s.t0, s.t1, 'wind', 0.7);
  return (t, lt) => {
    const e = E.out(prog(lt, 0.0, 0.55)); const r = popRect(R, e);
    cv.set(t, r[0], r[1], r[2], r[3], R.r, e, prog(lt, 0, 0.6));
    const m = E.io(prog(t, tP, 0.5)); O(p1, prog(lt, 0.4, 0.3) * (1 - m)); O(p2, m);
  };
}});

scene({id: 'orte', b0: 'P1', b1: 'P1', title: ['ECHTE ORTE', 'IM SIMULATOR'], init(g, s) {
  const t1 = s.t0 + 0.05, t2 = W('P1', 'Gassen') - 0.12, t3 = W('P1', 'Seilbahn') - 0.18, tE = s.t1;
  fullscreen({scene: s, tIn: s.t0, tOut: tE, fin: 0.3, fout: 0.3, whipIn: true, whipOut: true,
    segs: [{use: 'o1', t0: t1, map: ramp(t1, 0.6, [[t1, 0.85], [t2, 0.6]]), cam: push(t1, t2 + 0.4, 1.0, 1.1)},
           {use: 'o2', t0: t2, map: ramp(t2, 0.6, [[t2, 0.7], [t3, 1.0]]), whip: true, fade: 0.28, cam: push(t2, t3 + 0.4, 1.12, 1.0)},
           {use: 'o3', t0: t3, map: ramp(t3, 0.5, [[t3, 0.9], [tE, 0.6]]), whip: true, fade: 0.28, cam: push(t3, tE + 0.4, 1.0, 1.12)}],
    dim: t => 0, text: t => 1});
  const pills = ['deutsches eck', 'altstadtgasse', 'seilbahn'].map(n => fsPill(g, n));
  dscale(s.t0 - 0.1, s.t0 + 0.4, 0.85);
  go(s.t0 + 0.05, s.t0 + 0.7, [488, 330], {arc: -30});
  fly(s.t0 + 0.7, tE - 0.1, u => [488 - 10 * Math.sin(u * 6), 330 + 220 * u], E.io);
  ev(s.t0 - 0.1, 'whip'); ev(t2 - 0.08, 'whip'); ev(t3 - 0.08, 'whip'); ev(s.t0 + 0.3, 'pop');
  atmo(s.t0, t2, 'wind', 0.6); atmo(t3, s.t1, 'wind', 0.6);
  return (t, lt) => {
    pills.forEach((p, i) => { const a = i === 0 ? prog(lt, 0.3, 0.3) * (1 - prog(t, t2, 0.2)) : i === 1 ? prog(t, t2 + 0.15, 0.25) * (1 - prog(t, t3, 0.2)) : prog(t, t3 + 0.15, 0.25); O(p, a); });
  };
}});

scene({id: 'flug', b0: 'N1b', b1: 'N1b', title: ['WHOOP UND', 'FREESTYLER'], init(g, s) {
  const t1 = s.t0 + 0.05, t2 = W('N1b', 'Freestyler') - 0.3, tE = s.t1;
  fullscreen({scene: s, tIn: s.t0, tOut: tE, fin: 0.3, fout: 0.3, whipIn: true, whipOut: true,
    segs: [{use: 'whoop', t0: t1, map: ramp(t1, 0.55, [[t1, 1.0], [t2 - 0.8, 1.0], [t2, 0.5]]), cam: push(t1, t2 + 0.4, 1.0, 1.1)},
           {use: 'free', t0: t2, map: ramp(t2, 0.55, [[t2, 0.45], [t2 + 0.9, 1.15], [tE, 0.9]]), whip: true, fade: 0.28, cam: push(t2, tE + 0.4, 1.12, 1.0)}],
    dim: t => 0, text: t => 1});
  const pills = ['whoop: spielplatz', '5-zoll-freestyler: rhein'].map(n => fsPill(g, n));
  dscale(s.t0 - 0.1, s.t0 + 0.4, 0.85);
  go(s.t0 + 0.05, s.t0 + 0.7, [50, 330], {arc: 30});
  fly(s.t0 + 0.7, tE - 0.1, u => [50 + 8 * Math.sin(u * 5), 330 + 230 * u], E.io);
  ev(s.t0 - 0.1, 'whip'); ev(t2 - 0.08, 'whip'); ev(s.t0 + 0.3, 'pop');
  atmo(s.t0, t2 + 0.2, 'prop_whoop', 0.9); atmo(t2, s.t1, 'prop_free', 0.9); atmo(s.t0, s.t1, 'wind', 0.5);
  return (t, lt) => { O(pills[0], prog(lt, 0.3, 0.3) * (1 - prog(t, t2, 0.2))); O(pills[1], prog(t, t2 + 0.15, 0.25)); };
}});

const WR = {x: 20, y: 214, w: 500, h: 452, r: 26};
scene({id: 'werte', b0: 'N2', b1: 'N2', title: ['DEIN QUAD', 'DEINE WERTE'], init(g, s) {
  const R = WR;
  const tP = W('N2', 'PIDs') - 0.12, tG = W('N2', 'Gaskurve') - 0.12, tB = W('N2', 'Betaflight'), tE = s.t1;
  // 1,6x Zoom (f = 0,625 der Panelbreite), sanfter Zug von der Rate-Kurve zur Gaskurve
  const camR = camPath([[s.t0, 0.31, 0.43, 0.66], [tP, 0.34, 0.5, 0.62], [tG, 0.34, 0.5, 0.62], [tG + 1.0, 0.69, 0.56, 0.6], [tE, 0.7, 0.6, 0.58]]);
  const camP = camPath([[tP, 0.5, 0.4, 0.8], [tG, 0.5, 0.52, 0.7]]);
  const cv = clipView(g, [{use: 'wr', t0: s.t0 + 0.1, ss: 0.0, speed: 0.85, cam: camR},
                          {use: 'wp', t0: tP, ss: 0.2, speed: 0.85, fade: 0.2, cam: camP},
                          {use: 'wr', t0: tG, ss: 1.4, speed: 0.85, fade: 0.2, cam: camR}], R.r);
  const chips = [['RATES', 100, s.t0 + 0.3, tP], ['PIDs', 250, tP, tG], ['GASKURVE', 400, tG, s.t1]].map(([n, x, a, b]) => ({g: labelPill(g, x + 20, R.y + R.h - 26, n, 14), a, b, x: x + 20}));
  const pill = igPill(g, R.x + 62, R.y - 16, 'werkstatt');
  const per = rrPath(R.x, R.y, R.w, R.h, R.r, 22);
  dscale(s.t0 - 0.1, s.t0 + 0.4, 0.8);
  cues('werte', [{t: W('N2', 'Rates'), at: [chips[0].x, 692], el: chips[0].g, w: ['N2', 'Rates'], dep: s.t0},
                 {t: W('N2', 'PIDs'), at: [chips[1].x, 692], el: chips[1].g, w: ['N2', 'PIDs']},
                 {t: W('N2', 'Gaskurve'), at: [chips[2].x, 692], el: chips[2].g, w: ['N2', 'Gaskurve']},
                 {t: tB, at: [456, R.y - 14], box: [R.x, R.y, R.w, R.h], w: ['N2', 'Betaflight']}], {start: s.t0, end: s.t1});
  ev(s.t0 + 0.3, 'pop'); ev(tP, 'pop'); ev(tG, 'pop'); ev(tB, 'chime', 0.5);
  dfx(tB, 'spin');
  return (t, lt) => {
    const e = E.out(prog(lt, 0.0, 0.55)); const r = popRect(R, e);
    cv.set(t, r[0], r[1], r[2], r[3], R.r, e, prog(lt, 0, 0.6)); O(pill, prog(lt, 0.5, 0.3));
    chips.forEach(c => { const on = t >= c.a - 0.02 && t < c.b ? 1 : 0; c.g.setAttribute('opacity', (e * (0.4 + 0.6 * on)).toFixed(3)); });
  };
}});

scene({id: 'import', b0: 'N3', b1: 'N3', title: ['DEIN SETUP', 'PER EINFÜGEN'], init(g, s) {
  const R = WR;
  const tE = W('N3', 'importierst'), tF = W('N3', 'Einfügen');
  const camI = camPath([[s.t0, 0.5, 0.4, 0.9], [tE, 0.5, 0.42, 0.72], [tF - 0.3, 0.42, 0.62, 0.62], [s.t1, 0.4, 0.64, 0.6]]);
  const cv = clipView(g, [{use: 'wi', t0: s.t0 + 0.1, ss: 0.0, speed: 0.8, cam: camI}], R.r);
  const pill = igPill(g, R.x + 62, R.y - 16, 'werkstatt');
  const tag = labelPill(g, 270, R.y + 40, 'setup per einfügen', 14);
  const ok = G(g); circ(ok, 0, 0, 22, 'ln fd', {}); const okk = checkIcon(ok, 'ln'); okk.style.stroke = '#ff6a2b';
  const per = rrPath(R.x, R.y, R.w, R.h, R.r, 22);
  const tSet = W('N3', 'Setup');
  cues('import', [{t: tSet, at: [398, R.y + 46], el: tag, w: ['N3', 'Setup'], dep: s.t0},
                  {t: tF, at: [466, R.y + 80], el: ok, w: ['N3', 'Einfügen']}], {start: s.t0, end: s.t1});
  ev(s.t0 + 0.3, 'pop'); ev(tE, 'tick'); ev(tF + 0.1, 'chime', 0.6);
  return (t, lt) => {
    const e = E.out(prog(lt, 0.0, 0.55)); const r = popRect(R, e);
    cv.set(t, r[0], r[1], r[2], r[3], R.r, e, prog(lt, 0, 0.6)); O(pill, prog(lt, 0.5, 0.3));
    O(tag, prog(t, tSet, 0.3)); const ks = spring(t, tF - 0.1, 14, 0.5); T(ok, R.x + R.w - 14, R.y + 22, ks); D(okk, prog(t, tF + 0.05, 0.3));
  };
}});

scene({id: 'nacht', b0: 'N4', b1: 'N4', title: ['TAG UND NACHT', 'KOBLENZ LEUCHTET'], init(g, s) {
  const tU = W('N4', 'untergeht'), tL = W('N4', 'leuchten');
  const t0 = s.t0 + 0.05, tX = tU - 0.45, cam = push(t0, s.t1 + 0.6, 1.0, 1.16, 0.5, 0.52);
  const m = t => 0.5 + (t - t0) * 0.62;
  fullscreen({scene: s, tIn: s.t0, tOut: s.t1, fin: 0.35, fout: 0.35, whipIn: true, whipOut: true,
    segs: [{use: 'nt', t0, map: m, cam}, {use: 'nn', t0: tX, map: m, fade: 1.5, cam}],
    dim: t => 0, text: t => 1});
  const pill = fsPill(g, 'ingame: tag zu nacht');
  dscale(s.t0 - 0.1, s.t0 + 0.4, 0.85);
  go(s.t0 + 0.1, s.t0 + 1.0, [48, 330], {from: dend(), arc: -40});
  fly(s.t0 + 1.0, s.t1 - 0.2, u => [48 + 10 * Math.sin(u * 5), 330 + 280 * u], E.io);
  ev(s.t0 - 0.1, 'whip'); ev(s.t0 + 0.3, 'pop'); ev(tU - 1.6, 'riser'); ev(tU, 'sweep'); ev(tL - 0.3, 'sparkle');
  atmo(s.t0, tU + 0.3, 'wind', 0.5); atmo(tU - 0.2, s.t1 + 2.2, 'night', 1.0);
  return (t, lt) => { O(pill, prog(lt, 0.6, 0.3) * (1 - prog(t, tU - 0.6, 0.4))); bloomNight = 0; };
}});

scene({id: 'nacht2', b0: 'N4b', b1: 'N4b', title: ['NACHTS IN', 'KOBLENZ'], init(g, s) {
  const t1 = s.t0 + 0.05, t2 = W('N4b', 'Rhein') - 0.3, tE = s.t1;
  fullscreen({scene: s, tIn: s.t0, tOut: tE, fin: 0.3, fout: 0.3, whipIn: true, whipOut: true,
    segs: [{use: 's13', t0: t1, map: ramp(t1, 0.55, [[t1, 0.9], [t2, 0.7]]), cam: push(t1, t2 + 0.4, 1.0, 1.1)},
           {use: 's12', t0: t2, map: ramp(t2, 0.55, [[t2, 0.7], [tE, 0.55]]), whip: true, fade: 0.28, cam: push(t2, tE + 0.4, 1.12, 1.0)}],
    dim: t => 0, text: t => 1});
  const pills = ['altstadtgasse, nachts', 'rhein, nachts'].map(n => fsPill(g, n));
  dscale(s.t0 - 0.1, s.t0 + 0.4, 0.85);
  go(s.t0 + 0.05, s.t0 + 0.7, [488, 330], {arc: -30});
  fly(s.t0 + 0.7, tE - 0.1, u => [488 - 10 * Math.sin(u * 6), 330 + 220 * u], E.io);
  ev(t2 - 0.08, 'whip'); ev(s.t0 + 0.3, 'pop');
  atmo(s.t0, s.t1, 'night', 1.0);
  return (t, lt) => { O(pills[0], prog(lt, 0.3, 0.3) * (1 - prog(t, t2, 0.2))); O(pills[1], prog(t, t2 + 0.15, 0.25)); };
}});

scene({id: 'ende1', b0: 'S1', b1: 'S2', title: ['FPV KOBLENZ', 'DAS ERGEBNIS'], init(g, s) {
  const tS2 = B.S2.start;
  fullscreen({scene: s, tIn: s.t0, tOut: TOTAL + 0.2, fin: 0.5, fout: 0.1, whipIn: true,
    segs: [{use: 'fin', t0: s.t0, map: ramp(s.t0, 0.45, [[s.t0, 0.62], [s.t0 + 4, 0.5], [TOTAL, 0.45]]), cam: camPath([[s.t0, 0.5, 0.5, 1 / 1.0], [TOTAL, 0.5, 0.5, 1 / 1.1]])}],
    dim: t => 0.42, blur: t => 0, text: t => 1});
  dscale(s.t0 - 0.1, s.t0 + 0.4, 0.9); ev(s.t0 - 0.1, 'whip');
  const gl = G(g, {class: 'glow'});
  const card = rect(gl, 100, 256, 340, 388, 26, 'ln'); const cf = rect(g, 100, 256, 340, 388, 26, 'fs', {}); cf.style.display = ''; cf.setAttribute('fill', 'rgba(6,7,10,.7)');
  const hd = txt(g, 270, 304, 'FPV KOBLENZ', 'mont', 25); const hl = line(g, 140, 322, 400, 322, 'l3');
  const items = [['Echte', 'ECHTE KARTE'], ['deine', 'DEINE FUNKE'], ['Tag', 'TAG UND NACHT'], ['=dein', 'DEIN SETUP']].map((it, i) => {
    const y = 372 + i * 54; const gr = G(g); const c = circ(G(gr, {class: 'glow'}), 140, y, 15, 'ln', {}); const ck = G(gr); T(ck, 140, y, 1); const kk = checkIcon(ck, 'ln'); kk.style.stroke = '#ff6a2b';
    const lb = txt(gr, 172, y + 8, it[1], 'mont', 21, 'start');
    return {gr, c, kk, lb, t: W('S1', it[0], -0.05)}; });
  const btn = G(g); const bglow = G(btn, {class: 'glow'}); rect(bglow, 128, 568, 284, 54, 27, 'ln', {}); const bf = rect(btn, 128, 568, 284, 54, 27, 'fw', {}); bf.style.fill = '#e9eaee';
  const b1 = txt(btn, 270, 590, 'GEBAUT VON EINER KI,', 'mont', 14); b1.style.fill = '#0d0e11'; const b2 = txt(btn, 270, 608, 'GEFLOGEN VON DIR.', 'mont', 14); b2.style.fill = '#0d0e11';
  const src = txt(g, 270, 672, 'Daten: LVermGeo RLP, OpenStreetMap', 'mono', 12);
  cues('ende1', items.map((it, i) => ({t: it.t + 0.05, at: [466, 372 + i * 54], box: [112, 372 + i * 54 - 22, 316, 44], w: ['S1', ['Echte', 'deine', 'Tag', '=dein'][i]], dep: i ? undefined : s.t0})).concat([
                 {t: W('S2', 'Gebaut'), at: [452, 596], el: btn, w: ['S2', 'Gebaut']}]), {start: s.t0, end: TOTAL});
  items.forEach((it, i) => { dfx(it.t + 0.4, 'pop'); ev(it.t + 0.15, 'pop'); });
  ev(s.t0 + 0.2, 'pop'); ev(tS2, 'chime', 0.5);
  atmo(s.t0, TOTAL, 'night', 0.6);
  return (t, lt) => {
    D(card, E.out(prog(lt, 0.05, 0.8))); O(cf, prog(lt, 0.3, 0.4)); O(hd, prog(lt, 0.4, 0.4)); D(hl, prog(lt, 0.5, 0.5));
    items.forEach((it, i) => { const a = prog(lt, 0.5 + i * 0.1, 0.3); const on = spring(t, it.t, 14, 0.55);
      D(it.c, a); it.lb.setAttribute('opacity', 0.35 + 0.65 * clamp(on)); it.lb.style.display = a > 0 ? '' : 'none'; T(it.kk.parentNode, 140, 372 + i * 54, on); it.kk.style.display = on > 0 ? '' : 'none'; D(it.kk, clamp(on)); });
    const bk = spring(t, tS2 - 0.1, 12, 0.6); btn.setAttribute('transform', `translate(270 595) scale(${Math.max(bk, 0.001).toFixed(3)}) translate(-270 -595)`);
    src.style.opacity = 0.75 * prog(t, tS2 + 0.6, 0.5);
  };
}});

scene({id: 'ende2', b0: 'S3', b1: 'S3', title: ['SPEICHER DIR', 'DAS VIDEO'], init(g, s) {
  const gl = G(g, {class: 'glow'});
  const bm = path(gl, 'M215 270 H325 V570 L270 520 L215 570 Z', 'ln'); const bf = path(g, 'M215 270 H325 V570 L270 520 L215 570 Z', 'fs', {}); bf.style.display = ''; bf.setAttribute('fill', 'rgba(6,7,10,.55)');
  const star = G(g, {class: 'glow'}); const plus = path(star, 'M-14 0 H14 M0 -14 V14', 'ln'); plus.style.stroke = '#ff6a2b';
  const sp = [0, 1, 2, 3, 4, 5].map(i => { const a = i * 1.047 + 0.3; return path(g, `M${Math.cos(a) * 34} ${Math.sin(a) * 34} L${Math.cos(a) * 50} ${Math.sin(a) * 50}`, 'l2', {}); });
  const src = txt(g, 270, 672, 'Daten: LVermGeo RLP, OpenStreetMap', 'mono', 12);
  cues('ende2', [{t: W('S3', 'Speicher'), at: [364, 300], box: [215, 270, 110, 300], w: ['S3', 'Speicher'], dep: s.t0},
                 {t: W('S3', 'Video'), at: [322, 400], el: plus, w: ['S3', 'Video']}], {start: s.t0, end: be('S3') + 0.9});
  ev(s.t0 + 0.3, 'pop'); ev(s.t0 + 0.7, 'chime', 0.8); dfx(s.t0 + 0.7, 'spin');
  return (t, lt) => {
    D(bm, E.out(prog(lt, 0.1, 0.8))); O(bf, prog(lt, 0.5, 0.4));
    const k = spring(t, s.t0 + 0.75, 13, 0.5); T(star, 270, 400, k * 1.2);
    sp.forEach((e, i) => { const u = prog(t, s.t0 + 0.8, 0.6); e.setAttribute('transform', `translate(270 400)`); e.setAttribute('opacity', (u > 0 && u < 1 ? 1 - u : 0).toFixed(3)); D(e, E.out(u)); });
    src.style.opacity = 0.75;
  };
}});
