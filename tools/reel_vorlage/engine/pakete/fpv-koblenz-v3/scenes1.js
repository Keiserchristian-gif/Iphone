// ===== wiederverwendete Bilder =====
const BLD = [[0, 46, 70, 'g'], [50, 38, 100, 'f'], [92, 52, 64, 'g'], [148, 30, 150, 's'], [182, 54, 84, 'g'],
             [240, 44, 60, 'f'], [288, 36, 126, 't'], [328, 50, 76, 'g'], [382, 40, 98, 'f']];
function bldgD(x, y, w, h, k) {
  const top = y - h;
  if (k === 'g') return `M${x} ${y} V${top + 14} L${x + w / 2} ${top} L${x + w} ${top + 14} V${y}`;
  if (k === 'f') return `M${x} ${y} V${top} H${x + w} V${y}`;
  if (k === 's') return `M${x} ${y} V${top + 34} L${x + w / 2} ${top} L${x + w} ${top + 34} V${y}`;
  return `M${x} ${y} V${top + 18} H${x - 4} V${top} H${x + w + 4} V${top + 18} H${x + w} V${y}`;
}
function skyline(parent, x0, y0, sc = 1, withWins = true) {
  const g = G(parent), bl = [];
  BLD.forEach(([bx, bw, bh, k]) => {
    const p = path(g, bldgD(x0 + bx * sc, y0, bw * sc, bh * sc, k), 'ln');
    p.style.strokeWidth = (2.2 * Math.max(sc, 0.7)).toFixed(2);
    const wins = [];
    if (withWins) {
      const top = y0 - bh * sc;
      const rows = Math.floor((bh - 40) / 20), cols = Math.max(1, Math.floor((bw - 8) / 13));
      for (let r = 0; r < Math.max(1, rows); r++) for (let c = 0; c < cols; c++) {
        const wx = x0 + (bx + 8 + c * 13 + (bw - 8 - cols * 13) / 2) * sc, wy = top + (30 + r * 20) * sc;
        wins.push(rect(g, wx, wy, 7 * sc, 10 * sc, 1, 'l3', {}));
      }
    }
    bl.push({p, wins, x: x0 + (bx + bw / 2) * sc});
  });
  const rv = path(g, `M${x0 - 10 * sc} ${y0 + 16 * sc} q${30 * sc} ${-10 * sc} ${60 * sc} 0 t${60 * sc} 0 t${60 * sc} 0 t${60 * sc} 0 t${60 * sc} 0 t${60 * sc} 0 t${60 * sc} 0 t${60 * sc} 0`, 'l2');
  return {g, bl, river: rv};
}
function pilot(parent) {
  const g = G(parent);
  const body = path(g, 'M-58 104 Q-58 48 -24 38 L24 38 Q58 48 58 104 Z', 'l2 fs');
  const head = circ(g, 0, -4, 26, 'ln fs');
  const gog = G(g);
  rect(gog, -26, -14, 52, 18, 7, 'ln');
  const l1 = rect(gog, -23, -11, 20, 12, 4, 'fs', {}); const l2 = rect(gog, 3, -11, 20, 12, 4, 'fs', {});
  l1.setAttribute('fill', 'rgba(255,255,255,.35)'); l2.setAttribute('fill', 'rgba(255,255,255,.35)');
  const strap = path(g, 'M-26 -6 Q-34 -4 -30 8 M26 -6 Q34 -4 30 8', 'l2');
  const ant = path(g, 'M-18 -14 L-24 -32 M18 -14 L24 -32', 'l2');
  return {g, parts: [body, head, strap, ant]};
}
function pinIcon(parent, cls = 'ln') {
  const g = G(parent);
  path(g, 'M0 22 C-14 4 -17 -2 -17 -9 A17 17 0 1 1 17 -9 C17 -2 14 4 0 22 Z', cls, {});
  circ(g, 0, -9, 6, cls, {});
  return g;
}
function checkIcon(parent, cls = 'ln') { return path(parent, 'M-9 1 L-2 8 L10 -8', cls); }
function questionMark(parent, size, op = 1) {
  const t = txt(parent, 0, size * 0.36, '?', 'mont', size); t.setAttribute('opacity', op); return t;
}
const TRACK_D = 'M 150 330 C 150 262 262 246 312 290 C 362 334 424 306 442 366 C 458 424 404 468 346 478 C 290 488 282 540 228 560 C 160 584 88 560 90 494 C 92 438 152 424 150 330 Z';
function makeTrack(parent, dy = 34) {
  const g0 = G(parent); const g = G(g0); g.setAttribute('transform', `translate(0 ${dy})`);
  const halo = path(g, TRACK_D, 'l3'); halo.style.strokeWidth = 26; halo.style.stroke = 'rgba(255,255,255,.05)';
  const edge1 = path(g, TRACK_D, 'l2'); edge1.style.strokeWidth = 18; edge1.style.stroke = 'rgba(0,0,0,0)';
  const tr = path(g, TRACK_D, 'ln'); tr.style.strokeWidth = 2.6;
  const dashes = el('path', {d: TRACK_D, class: 'dash'}, g); dashes.style.strokeWidth = 1.5;
  const raw = ptsOf(tr, 500); const pts = raw.map(p => [p[0], p[1] + dy]);
  const gates = [];
  const frs = [0.06, 0.31, 0.56, 0.80], names = ['einsatz', 'frage', 'finte', 'haken'];
  frs.forEach((fr, i) => {
    const p = ptAt(raw, fr), q = ptAt(raw, fr + 0.01), p0 = ptAt(raw, fr - 0.01);
    let tx = q[0] - p0[0], ty = q[1] - p0[1]; const L = Math.hypot(tx, ty); tx /= L; ty /= L;
    const nx = -ty, ny = tx;
    const gg = G(g); T(gg, p[0], p[1], 1, 0);
    const bar = line(gg, nx * 24, ny * 24, -nx * 24, -ny * 24, 'ln'); bar.style.strokeWidth = 3.4;
    const p1 = circ(gg, nx * 24, ny * 24, 4.5, 'ln', {}); const p2 = circ(gg, -nx * 24, -ny * 24, 4.5, 'ln', {});
    [p1, p2].forEach(c => c.setAttribute('fill', '#e3e5ea'));
    let ox = p[0] - 275, oy = p[1] - 420; const ol = Math.hypot(ox, oy); ox /= ol; oy /= ol;
    const bgx = p[0] + ox * 38, bgy = p[1] + oy * 38;
    const badge = G(g); T(badge, bgx, bgy, 1, 0);
    circ(badge, 0, 0, 14, 'l2 fd', {});
    txt(badge, 0, 5.5, String(i + 1), 'mono', 16);
    const lb = txt(g, bgx + (ox > 0.3 ? 20 : ox < -0.3 ? -20 : 0), bgy + (Math.abs(ox) <= 0.3 ? (oy > 0 ? 30 : -22) : 4), names[i], 'mono', 13, ox > 0.3 ? 'start' : ox < -0.3 ? 'end' : 'middle');
    gates.push({gg, badge, lb, p, bar});
  });
  return {g: g0, pts, tr, dashes, gates, halo, frs, dy};
}
