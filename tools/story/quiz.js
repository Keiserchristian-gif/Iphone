// ===== Nacht-Quiz (Q-24 / Q-13): Bild fuer Bild aus render(t), Zonen nach docs/content/BRIEFING.md =====
// Buehne 540x960 (x2 = 1080x1920). Sicherheitszone: x 45..450, y 135..625 (= 90..900 / 270..1250 px).
const CFG = TLD.cfg; const KIND = CFG.kind; const Q24 = KIND === 'q24';
const BEAT = 60 / 133, SEG = 8 * BEAT, NP = Q24 ? 4 : 2, TEND = TLD.total;
const T_R = NP * SEG;                          // Beginn des Rasters
const T_F = TEND - (Q24 ? 8 : 4) * BEAT, K = (TEND - T_F) / (8 * BEAT);                   // Beginn des Schlusssegments (Aufruf und Loop)
const ZX = 247.5;                              // Mitte der Zone
const stage = document.getElementById('stage'); stage.style.width = '540px'; stage.style.height = '960px';
const main = document.getElementById('main'); main.setAttribute('width', 540); main.setAttribute('height', 960); main.setAttribute('viewBox', '0 0 540 960');
document.getElementById('grain').style.width = '580px'; document.getElementById('grain').style.height = '1000px';

// ---- Orte und Clips ----
const PLACES = [{k: 'de', n: 1, name: ['DEUTSCHES ECK']}, {k: 'ag', n: 2, name: ['ALTSTADTGASSE']}, {k: 'sb', n: 3, name: ['SEILBAHN']}, {k: 'br', n: 4, name: ['PFAFFENDORFER', 'BRÜCKE']}];
const PL = Q24 ? PLACES : [PLACES[0], PLACES[2]];
// Quellen: alle vier Orte als Tag/Nacht-Paare vom Kamera-Agenten (shots916v2/<Id>/<Id>.mp4, je 1080x1920, 30 fps; Dauer inkl. 0,5 s Handle)
CLIPSRC.Q1t = {f: 'Q1t/Q1t.mp4', d: 4.7}; CLIPSRC.Q1n = {f: 'Q1n/Q1n.mp4', d: 4.7};
CLIPSRC.Q2t = {f: 'Q2t/Q2t.mp4', d: 5.1}; CLIPSRC.Q2n = {f: 'Q2n/Q2n.mp4', d: 5.1};
CLIPSRC.Q3t = {f: 'Q3t/Q3t.mp4', d: 5.1}; CLIPSRC.Q3n = {f: 'Q3n/Q3n.mp4', d: 5.1};
CLIPSRC.Q4t = {f: 'Q4t/Q4t.mp4', d: 5.1}; CLIPSRC.Q4n = {f: 'Q4n/Q4n.mp4', d: 5.1};
if (window.QCLIPSRC) Object.assign(CLIPSRC, window.QCLIPSRC);
const SRCN = {1: 'Q1n', 2: 'Q2n', 3: 'Q3n', 4: 'Q4n'}, SRCT = {1: 'Q1t', 2: 'Q2t', 3: 'Q3t', 4: 'Q4t'};
PL.forEach(p => {
  p.un = useClip('q' + p.n + 'n', SRCN[p.n], 1080, 1920, {p916: true, grade: 'night'});
  p.ut = useClip('q' + p.n + 't', SRCT[p.n], 1080, 1920, {p916: true, grade: 'day'});
});
const HS = 0.5;                                // Handle am Clipanfang (s)

// ---- Vollbild-Ebenen ----
const fsEl = document.getElementById('fs');
function mkLayer() { const d = document.createElement('div'); d.className = 'layer'; const i = document.createElement('div'); i.className = 'in'; d.appendChild(i); fsEl.appendChild(d); return {d, i}; }
PL.forEach((p, i) => {
  p.t0 = i * SEG;
  p.L = mkLayer(); p.Ln = document.createElement('div'); p.Ld = document.createElement('div');
  [p.Ln, p.Ld].forEach(x => { x.style.cssText = 'position:absolute;inset:0;overflow:hidden'; p.L.i.appendChild(x); });
  p.un_upd = clipStack(p.Ln, [{use: p.un, t0: p.t0, ss: HS, speed: 1}]);
  p.ut_upd = clipStack(p.Ld, [{use: p.ut, t0: p.t0, ss: HS, speed: 1}]);
  p.tReveal = p.t0 + 2.6;
});
// Hintergrund im Raster (Denkmal, Nacht, unscharf, abgedunkelt)
const RB = mkLayer(); RB.d.style.filter = 'blur(10px)'; RB.i.style.transform = 'scale(1.08)';
const rb_upd = clipStack(RB.i, [{use: PL[0].un, t0: T_R, ss: 1.0, speed: 0.25, cam: camPath([[T_R, 0.5, 0.5, 1], [TEND, 0.5, 0.5, 1.12]])}]);
const rbDim = document.createElement('div'); rbDim.style.cssText = 'position:absolute;inset:0;background:#02030a;opacity:.62'; RB.d.appendChild(rbDim);
// Schluss: erstes Nachtbild (Schleife), eingefroren bei Clipzeit HS
const FN = mkLayer();
const fn_upd = clipStack(FN.i, [{use: PL[0].un, t0: 0, ss: HS, speed: 1e-9, cam: camPath([[0, 0.5, 0.5, 1], [TEND, 0.5, 0.5, 1]])}]);

const wedge = document.getElementById('wedge');
function renderPlaces(t) {
  PL.forEach((p, i) => {
    const inT = p.t0 - 0.15, outT = p.t0 + SEG + 0.15;
    const vis = t >= inT && t <= outT;
    if (!vis) { p.L.d.style.display = 'none'; return; }
    p.L.d.style.display = 'block';
    let x = 0, bl = 0;
    if (i > 0) { const e = E.out(prog(t, inT, 0.3)); x += (1 - e) * 55; bl += (1 - e) * 22; }
    const nextIn = (i + 1) * SEG - 0.15; const o = E.io(prog(t, nextIn, 0.3));
    if (i < NP - 1) { x -= o * 45; bl += o * 22; } else { const o2 = E.io(prog(t, T_R - 0.15, 0.3)); x -= o2 * 45; bl += o2 * 22; }
    p.L.d.style.transform = x ? `translateX(${x.toFixed(2)}%)` : '';
    p.L.i.style.filter = bl > 0.4 ? `blur(${bl.toFixed(1)}px)` : '';
    p.un_upd(t);
    // Zeitwisch Nacht -> Tag auf derselben Kamerabahn
    const e = E.io(prog(t, p.tReveal, 0.25));
    if (e > 0.0005) { p.Ld.style.display = ''; p.Ld.style.clipPath = `inset(0 ${(100 * (1 - e)).toFixed(2)}% 0 0)`; p.ut_upd(t); } else p.Ld.style.display = 'none';
  });
  // Wisch-Kante
  let w = 0, wx = 0;
  PL.forEach(p => { const e = prog(t, p.tReveal, 0.25); if (e > 0 && e < 1) { w = Math.sin(Math.PI * e); wx = E.io(e) * 540; } });
  wedge.style.opacity = w.toFixed(3); wedge.style.left = (wx - 1.5).toFixed(1) + 'px';
  // Raster-Hintergrund
  const rbA = E.io(prog(t, T_R - 0.25, 0.4));
  if (rbA > 0.002 && t < T_F + 3.0 * K) { RB.d.style.display = 'block'; RB.d.style.opacity = rbA.toFixed(3); rb_upd(t); } else RB.d.style.display = 'none';
  // Schlussbild (= erstes Bild des Videos)
  const ex = expand(t), fa = prog(t, EX0, 0.25 * K), P0 = PL[0];
  FN.d.style.clipPath = `inset(${(P0.ty * (1 - ex)).toFixed(1)}px ${((540 - P0.tx - TW) * (1 - ex)).toFixed(1)}px ${((960 - P0.ty - TH) * (1 - ex)).toFixed(1)}px ${(P0.tx * (1 - ex)).toFixed(1)}px round ${(14 * (1 - ex)).toFixed(1)}px)`;
  if (fa > 0.002) { FN.d.style.display = 'block'; FN.d.style.opacity = fa.toFixed(3); fn_upd(t); } else FN.d.style.display = 'none';
}

// ---- Verlaeufe oben/unten ----
function renderGrad(t) {
  document.getElementById('gtop').style.opacity = '0.9'; document.getElementById('gbot').style.opacity = '0.8';
}

// ---- Titel-Slot (gemeinsam fuer Titel, Zaehler, Ortsname) ----
const slotEl = document.getElementById('slot');
const hookLines = CFG.hook.title;
const SLOT = [];
function slotItem(a0, a1, lines, o = {}) { SLOT.push(Object.assign({a0, a1, lines}, o)); }
slotItem(-0.35, 2.66, hookLines, {first: true});
PL.forEach((p, i) => {
  if (i > 0) slotItem(p.t0 - 0.05, p.t0 + 2.66, [`${i + 1}/${NP}`, 'WELCHER ORT?']);
  slotItem(p.t0 + 2.66, p.t0 + SEG - 0.02, p.name);
});
slotItem(T_R - 0.05, T_F - 0.02, ['DAS WAREN', Q24 ? 'DIE VIER ORTE' : 'DIE ZWEI ORTE']);
slotItem(T_F, TEND - 0.55, ['SCHICK ES EINEM', 'KOBLENZER']);
slotItem(TEND - 0.5, TEND + 1.0, hookLines, {last: true});
SLOT.forEach(s => {
  const d = document.createElement('div'); d.className = 'si';
  d.innerHTML = s.lines.map(l => `<div class="sl"><span>${l}</span></div>`).join(''); slotEl.appendChild(d); s.el = d; d.style.display = 'none';
});
function fitSlot() { SLOT.forEach(s => { s.el.style.display = ''; s.el.querySelectorAll('.sl span').forEach(sp => { sp.style.transform = ''; const w = sp.getBoundingClientRect().width; if (w > 400) sp.style.transform = `scale(${(400 / w).toFixed(3)})`; }); s.el.style.display = 'none'; }); }
function renderSlot(t) {
  SLOT.forEach(s => {
    const inD = s.first ? 0.35 : 0.4, outD = 0.25;
    const a = s.first ? E.out(prog(t, s.a0, inD)) : E.out(prog(t, s.a0, inD));
    const o = s.last ? 0 : E.io(prog(t, s.a1 - outD, outD));
    const vis = t >= s.a0 && t <= s.a1 + 0.02;
    if (!vis) { s.el.style.display = 'none'; return; }
    s.el.style.display = '';
    const v = a * (1 - o);
    s.el.style.opacity = v.toFixed(3);
    s.el.style.transform = `translateY(${((1 - a) * 22 - o * 14).toFixed(2)}px)`;
    s.el.style.filter = `blur(${((1 - a) * 8 + o * 6).toFixed(2)}px)`;
  });
}

// ---- Countdown-Balken mit Drohne am Kopf ----
const bar = document.getElementById('bar'), barf = document.getElementById('barf');
const BAR = {x0: 45, w: 405, y: 262};
const rateWin = [];   // Raten-Fenster je Ort: Balken schrumpft von t0+0.15 bis t0+2.6
PL.forEach(p => rateWin.push([p.t0 + 0.15, p.t0 + 2.6]));
function barState(t) {
  for (let i = 0; i < rateWin.length; i++) {
    const [a, b] = rateWin[i];
    if (t >= a - 0.4 && t <= b + 0.35) { const p = prog(t, a, b - a); return {on: clamp(prog(t, a - 0.4, 0.3) * (1 - prog(t, b + 0.05, 0.3))), p}; }
  }
  if (t >= TEND - 0.5) return {on: prog(t, TEND - 0.5, 0.3), p: 0};          // Schleife: wie am Anfang
  return {on: 0, p: 0};
}
function renderBar(t) {
  const s = barState(t); bar.style.opacity = s.on.toFixed(3);
  barf.style.width = (BAR.w * (1 - s.p)).toFixed(1) + 'px';
}

// ---- Raster 2x2 (Q-13: 2x1) ----
const tilesEl = document.getElementById('tiles');
const TW = 190, TH = Q24 ? 110 : 230, GAPX = 12;
const TX = [ZX - TW - GAPX / 2, ZX + GAPX / 2];
const TY = Q24 ? [255, 400] : [262, 262];
PL.forEach((p, i) => {
  const col = Q24 ? i % 2 : i, row = Q24 ? Math.floor(i / 2) : 0;
  p.tx = TX[col]; p.ty = TY[row]; p.cx = p.tx + TW / 2; p.cy = p.ty + TH / 2;
  const d = document.createElement('div'); d.className = 'tile'; d.style.width = TW + 'px'; d.style.height = TH + 'px'; d.style.left = p.tx + 'px'; d.style.top = p.ty + 'px'; d.style.display = 'none';
  const inner = document.createElement('div'); inner.style.cssText = `position:absolute;left:0;top:0;width:${TW}px;height:${TH}px`; d.appendChild(inner); tilesEl.appendChild(d);
  const nm = document.createElement('div'); nm.className = 'tname'; nm.style.left = p.tx + 'px'; nm.style.top = (p.ty + TH + 5) + 'px'; nm.textContent = p.name.join(' '); nm.style.display = 'none'; tilesEl.appendChild(nm);
  p.tile = d; p.tname = nm; p.tUpd = clipStack(inner, [{use: p.un, t0: T_R, ss: 0.6 + 0.3 * i, speed: 0.25, cam: camPath([[T_R, 0.5, 0.5, 1], [T_R + 3, 0.5, 0.56, 1], [T_R + 6, 0.5, 0.5, 1.12], [TEND, 0.5, 0.46, 1.0]])}]);
  p.tPop = T_R + 0.3 + i * 0.22;
  p.tLift = T_R + 1.2 + i * (Q24 ? 1.9 : 2.2);       // jede ca. 2 s hebt sich eine Kachel
});
const EX0 = T_F + 0.5 * K, EX1 = T_F + 2.1 * K;   // Kachel 1 wird zum Vollbild (Schlussbild = erstes Bild)
const expand = t => E.io(prog(t, EX0, EX1 - EX0));
function renderTiles(t) {
  const z = expand(t);
  PL.forEach((p, i) => {
    const k = spring(t, p.tPop, 14, 0.55), alive = t >= p.tPop - 0.01 && t < T_F + 3.0 * K;
    if (!alive) { p.tile.style.display = 'none'; p.tname.style.display = 'none'; return; }
    p.tile.style.display = ''; p.tname.style.display = '';
    const lift = Math.exp(-Math.pow((t - (p.tLift + 0.5)) / 0.55, 2));
    let sc = (0.55 + 0.45 * clamp(k, 0, 1.2)) * (1 + 0.07 * lift);
    let tx = 0, ty = 0, op = clamp(k * 1.6) * (i === 0 ? 1 - prog(t, EX0, 0.3 * K) : 1 - prog(t, T_F + 0.1 * K, 0.4 * K));
    const wx = p.cx, wy = p.cy;
    p.tile.style.transform = `translate(${tx.toFixed(2)}px,${ty.toFixed(2)}px) scale(${sc.toFixed(4)})`;
    p.tile.style.opacity = Math.max(0, op).toFixed(3);
    const oz = 1 - clamp(z * 3);   // Umrandung blendet beim Zoom aus (kein Strich durch den Titel)
    p.tile.style.boxShadow = `0 0 0 ${((1.6 + 1.6 * lift) * oz).toFixed(1)}px rgba(255,255,255,${((0.7 + 0.3 * lift) * oz).toFixed(2)}),0 0 ${((12 + 22 * lift) * oz).toFixed(0)}px rgba(255,255,255,${((0.3 + 0.3 * lift) * oz).toFixed(2)})`;
    p.tUpd(t);
    p.tname.style.transform = `translate(${(wx - p.cx).toFixed(2)}px,${(wy - p.cy).toFixed(2)}px)`;
    p.tname.style.opacity = Math.max(0, clamp(k * 1.6) * (1 - prog(t, T_F + 0.1 * K, 0.3 * K))).toFixed(3);
  });
}

// ---- Quellenzeile (Schlusssegment) ----
const srcEl = document.getElementById('src');
srcEl.innerHTML = 'Simulation · Stimme: KI-Stimme (Thorsten-Voice, CC0)<br>Karten: LVermGeo RLP, OpenStreetMap';
function renderSrc(t) { srcEl.style.opacity = (0.9 * prog(t, T_F + 0.5 * K, 0.4) * (1 - prog(t, TEND - 0.6, 0.3))).toFixed(3); }

// ---- Maskottchen: kleine orange FPV-Drohne ----
const illu = G(main, {id: 'illu'});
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
rect(dBody, -8.5, -13, 17, 27, 6, 'ln', {}).setAttribute('style', 'fill:#ff6a2b;stroke:#ffc2a3;stroke-width:1.6;');
rect(dBody, -5.5, -3, 11, 11, 3, 'ln', {}).setAttribute('style', 'fill:#c8481a;stroke:none;');
circ(dBody, 0, -11, 4.2, 'ln', {}).setAttribute('style', 'fill:#14100e;stroke:#fff;stroke-width:1.4;');
circ(dBody, -1.3, -12.3, 1.1, 'ln', {}).setAttribute('style', 'fill:#fff;stroke:none;');
circ(dBody, -4, 11.5, 1.5, 'ln', {}).setAttribute('style', 'fill:#fff;stroke:none;'); circ(dBody, 4, 11.5, 1.5, 'ln', {}).setAttribute('style', 'fill:#ff3b3b;stroke:none;');
// Bahn: Raten (Balkenkopf), Aufloesung (Pop), Raster (Runde ueber die Kacheln), Schluss (zurueck an den Balkenanfang)
const BEATS_TICK = [];
PL.forEach((p, i) => {
  const a = rateWin[i][0], b = rateWin[i][1];
  const start = i === 0 ? [BAR.x0 + BAR.w, BAR.y] : dend();
  go(i === 0 ? 0.0 : p.t0 - 0.35, i === 0 ? 0.01 : p.t0 + 0.1, [BAR.x0 + BAR.w, BAR.y], {from: start, arc: -14});
  fly(a, b, u => [BAR.x0 + BAR.w * (1 - u), BAR.y], E.lin);
  dfx(p.tReveal + 0.1, 'pop'); if (i === 0) dfx(0.0, 'nod');
  // nach der Aufloesung: kurz am linken Balkenende schweben
  fly(b, p.t0 + SEG - 0.4, u => [BAR.x0 + 2 * Math.sin(u * 7), BAR.y - 3 * Math.sin(u * 5)], E.lin);
});
{ // Raster: Rundflug ueber die Kacheln (je Kachel zum Hebe-Zeitpunkt), Salto bei der Simulation-Aussage
  go(T_R - 0.35, T_R + 0.1, [PL[0].tx + TW + 4, PL[0].ty - 14], {arc: 20});
  PL.forEach((p, i) => { const c = [p.tx + TW - 6, p.ty - 16]; go(p.tLift - 0.1, p.tLift + 0.5, c, {arc: i % 2 ? 22 : -22}); });
  const tSim = TLD.beats.find(b => b.id === 'K3') ? W('K3', 'Alles') : T_R + 6; dfx(tSim, 'spin');
  go(T_F + 0.1, T_F + 0.8 * K + 0.1, [BAR.x0 + BAR.w, BAR.y + 40], {arc: -26});
  go(TEND - 0.6, TEND - 0.05, [BAR.x0 + BAR.w, BAR.y], {arc: 14});
}
DSEG.sort((a, b) => a.t0 - b.t0);
const DS = 0.62;
function renderDrone(t) {
  const p = dpos(t), p2 = dpos(t + 0.04), p0 = dpos(t - 0.04);
  const vx = (p2[0] - p0[0]) / 0.08, vy = (p2[1] - p0[1]) / 0.08;
  let rot = clamp(vx * 0.06, -22, 22), sc = DS * 1.3 / 1.3, oy = 2.0 * Math.sin(t * 3.1), ox = 1.2 * Math.sin(t * 2.3 + 1);
  for (const f of DFX) { const d = t - f.t; if (d < 0 || d > 0.9) continue;
    if (f.type === 'pop') sc *= 1 + 0.38 * Math.exp(-d * 6) * Math.cos(d * 22);
    if (f.type === 'spin') rot += 360 * E.io(clamp(d / 0.7));
    if (f.type === 'nod') oy += -6 * Math.exp(-d * 6) * Math.sin(d * 18); }
  sc *= 1.3 * clamp(spring(t, -0.3, 12, 0.6), 0, 1.5);
  T(droneG, p[0] + ox, p[1] + oy, sc, rot);
  rotors.forEach((r, i) => r.bl.setAttribute('transform', `rotate(${((t * r.k * r.d) % 360).toFixed(1)})`));
}

// ---- Untertitel (Karaoke, Wort fuer Wort) ----
const subsEl = document.getElementById('subs'); subsEl.style.cssText += ';left:45px;width:405px;top:540px';
const chunks = [];
const SUB = {size: 30, maxW: 395, maxc: 23};
function makeChunks() {
  TLD.beats.forEach(b => {
    const words = b.words; const tot = words.reduce((a, w) => a + w.w.length + 1, 0);
    const n = Math.max(1, Math.ceil((tot - 1) / SUB.maxc)); const per = tot / n;
    const lines = Array.from({length: n}, () => []); let cum = 0;
    words.forEach(w => { const l = w.w.length + 1; const li = Math.min(n - 1, Math.floor((cum + l / 2) / per)); lines[li].push(w); cum += l; });
    lines.filter(l => l.length).forEach(ws => {
      const d = document.createElement('div'); d.className = 'line'; d.style.fontSize = SUB.size + 'px';
      d.innerHTML = ws.map(() => '<div class="box"></div>').join('') + ws.map(w => `<span class="w">${w.w}</span>`).join('');
      subsEl.appendChild(d);
      chunks.push({ws, el: d, boxes: [...d.querySelectorAll('.box')], spans: [...d.querySelectorAll('.w')], t0: ws[0].s, t1: ws[ws.length - 1].e});
    });
  });
  chunks.sort((a, b) => a.t0 - b.t0);
  chunks.forEach(c => {
    c.el.style.visibility = 'hidden'; c.el.style.opacity = 0;
    const W0 = c.el.getBoundingClientRect().width; const sc = W0 > SUB.maxW ? SUB.maxW / W0 : 1; c.sc = sc; c.W0 = W0;
    c.rects = c.spans.map(sp => ({x: sp.offsetLeft, w: sp.offsetWidth}));
    c.boxes.forEach((bx, i) => { bx.style.left = c.rects[i].x + 'px'; bx.style.width = c.rects[i].w + 'px'; bx.style.opacity = 0; });
    c.es = []; c.ws.forEach((w, i) => c.es.push(i === 0 ? w.s : Math.max(w.s, c.es[i - 1] + 0.075)));
    c.el.style.marginLeft = (-W0 / 2) + 'px';
  });
}
function renderSubs(t) {
  let cur = -1; chunks.forEach((c, i) => { if (c.t0 <= t) cur = i; });
  chunks.forEach((c, i) => { if (i !== cur && c.el.style.visibility !== 'hidden') { c.el.style.visibility = 'hidden'; c.el.style.opacity = 0; } });
  if (cur < 0) return;
  const c = chunks[cur], nx = chunks[cur + 1];
  const vin = E.out(prog(t, c.t0 - 0.04, 0.14)); let vout = 0;
  if (!nx || nx.t0 - c.t1 > 0.35) vout = prog(t, c.t1 + 0.4, 0.25);
  const v = vin * (1 - vout);
  c.el.style.visibility = v > 0.001 ? 'visible' : 'hidden'; c.el.style.opacity = v.toFixed(3);
  c.el.style.transform = `translateY(${((1 - vin) * 8).toFixed(2)}px) scale(${c.sc.toFixed(4)})`;
  const es = c.es;
  c.ws.forEach((w, i) => {
    const on = E.out(prog(t, es[i] - 0.02, 0.05));
    const offT = i < c.ws.length - 1 ? es[i + 1] - 0.02 : Math.max(c.t1 + 0.14, es[i] + 0.2);
    const off = i < c.ws.length - 1 ? E.io(prog(t, offT, 0.05)) : E.io(prog(t, offT, 0.12));
    const al = on * (1 - off); c.boxes[i].style.opacity = al.toFixed(3);
    const spoken = t >= es[i] - 0.015 ? 1 : 0; const dark = al > 0.5;
    c.spans[i].style.color = dark ? 'rgb(11,12,14)' : `rgba(255,255,255,${spoken ? 0.97 : 0.33})`;
    c.spans[i].style.textShadow = al > 0.5 ? 'none' : '0 2px 14px rgba(0,0,0,.7)';
  });
}

// ---- Ton-Ereignisse und Atmo (fuer audio_quiz.py) ----
for (let k = 0; k < Math.round(TEND / BEAT); k++) { const t = k * BEAT; const inRate = rateWin.some(([a, b]) => t >= a && t < b); if (inRate) ev(t, 'tick', 0.5); }
PL.forEach((p, i) => { ev(p.tReveal, 'sweep', 0.6); ev(p.tReveal + 0.05, 'chime', 0.7); ev(p.tReveal + 0.12, 'pop', 0.8); if (i > 0) ev(p.t0 - 0.2, 'whip', 0.9); });
ev(T_R - 0.2, 'whip', 0.9); PL.forEach(p => ev(p.tPop, 'pop', 0.7)); ev(T_F - 0.1, 'riser', 0.8); ev(TEND - 0.5, 'whip', 0.9);
PL.forEach(p => ev(p.tLift, 'tick', 0.7));
atmo(0, TEND, 'night', 0.7); atmo(0, T_R, 'water', 0.4);

function render(t) {
  renderPlaces(t); renderGrad(t); renderSlot(t); renderBar(t); renderTiles(t); renderSrc(t); renderDrone(t); renderSubs(t);
  const f = Math.round(t * 30);
  document.getElementById('grain').style.transform = `translate(${(f * 37) % 40 - 20}px,${(f * 91) % 40 - 20}px)`;
}
window.render = render;
window.EVENTS = EV; window.ATMO = ATMO; window.CLIPUSE = CLIPUSE; window.CLIPSRC = CLIPSRC; window.SCENES = []; window.CHAPTERS = [];
window.ZONE = {x0: 45, x1: 450, y0: 135, y1: 625};
window.ready = (async () => {
  await document.fonts.ready; await document.fonts.load('800 40px Mont'); await document.fonts.load('700 14px Mono'); await document.fonts.load('700 11px Mont');
  const cv = document.createElement('canvas'); cv.width = cv.height = 256; const cx = cv.getContext('2d'); const id = cx.createImageData(256, 256); const r = seeded(99);
  for (let i = 0; i < 256 * 256; i++) { const v = Math.floor(r() * 255); id.data[i * 4] = v; id.data[i * 4 + 1] = v; id.data[i * 4 + 2] = v; id.data[i * 4 + 3] = 255; }
  cx.putImageData(id, 0, 0); document.getElementById('grain').style.backgroundImage = `url(${cv.toDataURL()})`;
  fitSlot(); makeChunks(); render(0); return true;
})();
