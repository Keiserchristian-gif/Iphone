// Hilfsfunktionen fuer das Erklaervideo: Zeit, Easing, Federn, SVG-Bausteine, Drohnen-Pfade.
const P = new URLSearchParams(location.search);
const FMT = P.get('fmt') || '9x16';
const LAY = FMT === '16x9'
  ? {W: 960, H: 540, titleY: 22, titleSize: 31, titleMaxW: 700, illuCx: 480, illuCy: 262, illuS: 0.70, subY: 436, subSize: 27,
     subMaxW: 880, maxc: 46, tlY: 506, tlX0: 70, tlX1: 890}
  : {W: 540, H: 960, titleY: 84, titleSize: 42, titleMaxW: 470, illuCx: 270, illuCy: 440, illuS: 1, subY: 716, subSize: 33,
     subMaxW: 500, maxc: 23, tlY: 812, tlX0: 36, tlX1: 504};
const NS = 'http://www.w3.org/2000/svg';
const TLD = window.TL;
const TOTAL = TLD.total;
const B = {};
TLD.beats.forEach(b => B[b.id] = b);
const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));
const lerp = (a, b, t) => a + (b - a) * t;
const prog = (t, a, d) => clamp((t - a) / d);
const E = {
  io: t => t < .5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2,
  out: t => 1 - Math.pow(1 - t, 3),
  out5: t => 1 - Math.pow(1 - t, 5),
  in: t => t * t * t,
  lin: t => t,
  back: t => { const c1 = 1.70158, c3 = c1 + 1; return 1 + c3 * Math.pow(t - 1, 3) + c1 * Math.pow(t - 1, 2); },
};
// gedaempfte Feder: 0 vor t0, schwingt um 1 herum ein (Ueberschwingen)
function spring(t, t0, w = 15, z = 0.5) {
  if (t < t0) return 0;
  const x = t - t0, wd = w * Math.sqrt(1 - z * z);
  return 1 - Math.exp(-z * w * x) * (Math.cos(wd * x) + z * w / wd * Math.sin(wd * x));
}
const bs = id => B[id].start, be = id => B[id].end;
function W(id, pre, off = 0) {   // Startzeit des Worts, das mit "pre" beginnt ("=wort": genau dieses Wort)
  const ex = pre[0] === '='; if (ex) pre = pre.slice(1);
  const w = B[id].words.find(x => { const a = x.w.toLowerCase().replace(/[^a-zäöüß0-9-]/g, ''); return ex ? a === pre.toLowerCase() : a.startsWith(pre.toLowerCase()); });
  if (!w) throw new Error('Wort nicht gefunden ' + id + ' ' + pre);
  return w.s + off;
}
const EV = [];                                  // Ton-Ereignisse fuer sfx
function ev(t, type, gain = 1) { EV.push({t: +t.toFixed(3), type, gain}); }

function el(tag, attrs, parent) {
  const e = document.createElementNS(NS, tag);
  if (attrs) for (const k in attrs) e.setAttribute(k, attrs[k]);
  if (parent) parent.appendChild(e);
  return e;
}
const G = (parent, attrs) => el('g', attrs, parent);
function T(e, x, y, s = 1, r = 0) {
  e.setAttribute('transform', `translate(${x.toFixed(2)} ${y.toFixed(2)}) rotate(${r.toFixed(2)}) scale(${Math.max(s, 0.0001).toFixed(4)})`);
}
function path(parent, d, cls = 'ln', extra) { return el('path', Object.assign({d, class: cls, pathLength: 1}, extra), parent); }
function rect(parent, x, y, w, h, r, cls = 'ln', extra) {
  return el('rect', Object.assign({x, y, width: w, height: h, rx: r || 0, class: cls, pathLength: 1}, extra), parent);
}
function circ(parent, cx, cy, r, cls = 'ln', extra) { return el('circle', Object.assign({cx, cy, r, class: cls, pathLength: 1}, extra), parent); }
function ell(parent, cx, cy, rx, ry, cls = 'ln', extra) { return el('ellipse', Object.assign({cx, cy, rx, ry, class: cls, pathLength: 1}, extra), parent); }
function line(parent, x1, y1, x2, y2, cls = 'ln', extra) { return el('line', Object.assign({x1, y1, x2, y2, class: cls, pathLength: 1}, extra), parent); }
function txt(parent, x, y, s, cls = 'mono', size = 14, anchor = 'middle', extra) {
  const e = el('text', Object.assign({x, y, class: cls, 'font-size': size, 'text-anchor': anchor}, extra), parent);
  e.textContent = s; return e;
}
// Aufzeichnen (stroke-dashoffset); p 0..1
function D(e, p) {
  p = clamp(p);
  if (p <= 0.0004) { e.style.display = 'none'; return; }
  e.style.display = '';
  e.style.strokeDasharray = '1 2';
  e.style.strokeDashoffset = (1 - p).toFixed(4);
}
function O(e, v) { v = clamp(v); e.setAttribute('opacity', v.toFixed(3)); e.style.display = v <= 0.002 ? 'none' : ''; }
function seeded(seed) { let s = seed >>> 0; return () => { s = (s * 1664525 + 1013904223) >>> 0; return s / 4294967296; }; }
function chip(parent, x, y, str, size = 13) {          // kleine Beschriftung mit Rahmen (Monospace)
  const g = G(parent), w = str.length * size * 0.62 + 18;
  rect(g, x - w / 2, y - size * 0.95, w, size * 1.9, 6, 'l2', {});
  txt(g, x, y + size * 0.36, str, 'mono', size);
  return g;
}
function ptsOf(pathEl, n = 400) {
  const L = pathEl.getTotalLength(), pts = [];
  for (let i = 0; i <= n; i++) { const p = pathEl.getPointAtLength(L * i / n); pts.push([p.x, p.y]); }
  return pts;
}
function ptAt(pts, u) {            // u in 0..1 (zyklisch erlaubt)
  u = ((u % 1) + 1) % 1; const f = u * (pts.length - 1), i = Math.floor(f), r = f - i;
  const a = pts[i], b = pts[Math.min(i + 1, pts.length - 1)];
  return [lerp(a[0], b[0], r), lerp(a[1], b[1], r)];
}

// ---- Szenen und Drohnen-Bahn ----
const scenes = [];
function scene(o) { scenes.push(o); return o; }
const DSEG = [];                    // Bahn-Abschnitte {t0,t1,f(u)->[x,y],ease}
const DSCALE = [];                  // {t0,t1,s}
const DFX = [];                     // {t,type}
function dpos(t) {
  if (!DSEG.length) return [0, 0];
  let seg = DSEG[0];
  for (const s of DSEG) if (s.t0 <= t) seg = s;
  if (t < seg.t0) return seg.f(0);
  const u = clamp((t - seg.t0) / (seg.t1 - seg.t0));
  return seg.f((seg.ease || E.io)(u));
}
function dend() { const s = DSEG[DSEG.length - 1]; return s ? s.f(1) : [0, 0]; }
function go(t0, t1, to, o = {}) {   // gerade/gebogene Fahrt von der letzten Position nach "to"
  const from = o.from || dend(), arc = o.arc || 0;
  const dx = to[0] - from[0], dy = to[1] - from[1], len = Math.hypot(dx, dy) || 1;
  const nx = -dy / len, ny = dx / len;
  DSEG.push({t0, t1, ease: o.ease, f: u => [lerp(from[0], to[0], u) + nx * arc * Math.sin(Math.PI * u),
                                            lerp(from[1], to[1], u) + ny * arc * Math.sin(Math.PI * u)]});
}
function fly(t0, t1, f, ease) { DSEG.push({t0, t1, f, ease}); }
function dscale(t0, t1, s) { DSCALE.push({t0, t1, s}); }
function dfx(t, type) { DFX.push({t, type}); }

// ---- Drohnen-Cues (v3): Drohne fliegt zum gerade gesprochenen Element ----
// list: [{t: Wortzeit, at:[x,y] Drohnenposition, el|box: Zielelement (Pruefung), w:[beat,wort], dur, dep}]
// Abflug ~0,2 s VOR dem Schluesselwort, Ankunft <= ~0,3 s danach, danach Schweben bis zum naechsten Abflug.
const CHECKS = [];
function cues(sid, list, o = {}) {
  let pos = o.from || dend(), free = o.start != null ? o.start : -1e9;
  const plan = list.map(c => {
    const dist = Math.hypot(c.at[0] - pos[0], c.at[1] - pos[1]);
    const dur = c.dur || clamp(dist / 900, 0.3, 0.5);
    const dep = Math.max(c.dep != null ? c.dep : c.t - 0.2, free);
    const p = {c, from: pos, dep, arr: dep + dur}; pos = c.at; free = p.arr + 0.04; return p;
  });
  plan.forEach((p, i) => {
    const c = p.c, to = c.at;
    go(p.dep, p.arr, to, {from: p.from, arc: c.arc != null ? c.arc : 18 * (i % 2 ? 1 : -1), ease: c.ease});
    const end = i + 1 < plan.length ? plan[i + 1].dep : (o.end != null ? o.end : p.arr + 1.0);
    if (end > p.arr + 0.02) { const cyc = Math.max(1, Math.round((end - p.arr) * 0.8));
      fly(p.arr, end, u => [to[0] + 3 * Math.sin(2 * Math.PI * cyc * u), to[1] + 2.5 * (Math.cos(2 * Math.PI * cyc * u) - 1)], E.lin); }
    CHECKS.push({id: sid + '#' + i, scene: sid, t: c.t, tc: i + 1 < plan.length ? Math.min(c.t + 0.35, plan[i + 1].dep + 0.05) : c.t + 0.35, el: c.el || null, box: c.box || null, w: c.w || null, arr: p.arr, dep: p.dep});
  });
  return plan;
}


const ATMO = [];                  // Atmo-Betten {t0,t1,type,gain}
function atmo(t0, t1, type, gain = 1) { ATMO.push({t0: +t0.toFixed(2), t1: +t1.toFixed(2), type, gain}); }
