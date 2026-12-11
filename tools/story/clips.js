// ===== Ingame-Clips: Nutzungen (Zuschnitt), Bildfolgen-Ansicht, Fenster im Neon-Stil, Vollbild-Ebene =====
const CLIPDIR = P.get('cf') || '../clipframes';
// Quelle: relativer Pfad unter film/shots (bzw. film/shots916), Dauer in Sekunden (inkl. Handles)
const CLIPSRC = {
  S01: {f: 'S01_wiese/S01_wiese.mp4', d: 6.5}, S02: {f: 'S02_gelaende/S02_gelaende.mp4', d: 3.5},
  S03: {f: 'S03_rohbau/S03_rohbau.mp4', d: 3.5}, S04: {f: 'S04_fertig/S04_fertig.mp4', d: 3.5},
  S05: {f: 'S05_denkmal_tag/S05_denkmal_tag.mp4', d: 4.5}, S06: {f: 'S06_gasse_tag/S06_gasse_tag.mp4', d: 4.5},
  S07: {f: 'S07_seilbahn/S07_seilbahn.mp4', d: 4.0}, S08: {f: 'S08_whoop_spielplatz/S08_whoop_spielplatz.mp4', d: 5.0},
  S09: {f: 'S09_freestyler_rhein/S09_freestyler_rhein.mp4', d: 5.0},
  S11t: {f: 'S11_nacht_umschalten/_tag/S11_nacht_umschalten_tag.mp4', d: 4.5},
  S11n: {f: 'S11_nacht_umschalten/_nacht/S11_nacht_umschalten_nacht.mp4', d: 4.5},
  S12: {f: 'S12_nacht_wasser/S12_nacht_wasser.mp4', d: 5.0}, S13: {f: 'S13_nacht_gasse/S13_nacht_gasse.mp4', d: 4.0},
  S14: {f: 'S14_finale/S14_finale.mp4', d: 5.5},
  Wr: {f: 'S10_werkstatt/S10_werkstatt_rates.mp4', d: 4.0}, Wp: {f: 'S10_werkstatt/S10_werkstatt_pids.mp4', d: 4.0},
  Wi: {f: 'S10_werkstatt/S10_werkstatt_import.mp4', d: 4.0},
};
const CLIPUSE = {};
// ow/oh: Ausgabegroesse der Bildfolge (Pixel); cx/cy: Zuschnittmitte (Anteil), zoom: Ausschnittsverkleinerung,
// p916: bevorzugt natives Hochformat-Clip (film/shots916), falls vorhanden
function useClip(name, src, ow, oh, o = {}) { CLIPUSE[name] = Object.assign({src, ow, oh, cx: 0.5, cy: 0.5, zoom: 1, p916: false}, o); return name; }
const DECODES = [];
window.flushDecodes = () => { const p = Promise.all(DECODES.splice(0)); return p; };
function mkimg() {
  const i = document.createElement('img'); i.style.cssText = 'position:absolute;left:0;top:0;width:100%;height:100%;object-fit:cover;display:block';
  i.decoding = 'sync'; return i;
}
function setImg(i, url) { if (i.dataset.u === url) return; i.dataset.u = url; i.src = url; DECODES.push(i.decode().catch(() => {})); }
function frameUrl(use, k) { return `${CLIPDIR}/${use}/f${String(k + 1).padStart(4, '0')}.jpg`; }
// Geschwindigkeits-Rampe: pts [[tAbs, speed], ...] (weich interpoliert) -> Abbildung Zeit -> Clip-Sekunde
function ramp(t0, ss, pts) {
  const dt = 1 / 120, n = 1500, cum = [ss];
  const sp = t => { if (t <= pts[0][0]) return pts[0][1]; for (let i = 1; i < pts.length; i++) if (t <= pts[i][0]) return lerp(pts[i - 1][1], pts[i][1], E.io(prog(t, pts[i - 1][0], pts[i][0] - pts[i - 1][0]))); return pts[pts.length - 1][1]; };
  for (let i = 0; i < n; i++) cum.push(cum[i] + sp(t0 + i * dt) * dt);
  return t => { const x = clamp((t - t0) / dt, 0, n - 1.001), i = Math.floor(x); return cum[i] + (cum[i + 1] - cum[i]) * (x - i); };
}
// Kamerafahrt in der Bildfolge: keys [[tAbs, u, v, f], ...] -> {u, v, f}; f = sichtbarer Anteil der Bildbreite (1/Zoom)
function camPath(keys) {
  return t => { if (t <= keys[0][0]) return {u: keys[0][1], v: keys[0][2], f: keys[0][3]};
    for (let i = 1; i < keys.length; i++) if (t <= keys[i][0]) { const e = E.io(prog(t, keys[i - 1][0], keys[i][0] - keys[i - 1][0])), a = keys[i - 1], b = keys[i];
      return {u: lerp(a[1], b[1], e), v: lerp(a[2], b[2], e), f: lerp(a[3], b[3], e)}; }
    const k = keys[keys.length - 1]; return {u: k[1], v: k[2], f: k[3]}; };
}
// Bildfolgen-Ansicht in einem div. segs: [{use, t0 (absolut), ss (Clip-Sekunde), speed | map(t), fade, whip, cam(t)}]
function clipStack(div, segs) {
  const L = segs.map(sg => {
    const wrap = document.createElement('div'); wrap.style.cssText = 'position:absolute;inset:0;display:none';
    const a = mkimg(), b = mkimg(); b.style.opacity = 0; wrap.appendChild(a); wrap.appendChild(b); div.appendChild(wrap);
    const u = CLIPUSE[sg.use]; return {sg, wrap, a, b, d: CLIPSRC[u.src].d, use: sg.use, fa: u.ow / u.oh};
  });
  return t => {
    const dw = parseFloat(div.style.width) || LAY.W, dh = parseFloat(div.style.height) || LAY.H;
    L.forEach((l, i) => {
      const sg = l.sg, nx = L[i + 1], fade = sg.fade == null ? (sg.whip ? 0.3 : 0.3) : sg.fade;
      const nfade = nx ? (nx.sg.fade == null ? 0.3 : nx.sg.fade) : 0;
      const hideAt = nx ? nx.sg.t0 + nfade : 1e9;
      const vis = t >= sg.t0 - 0.03 && t <= hideAt + 0.03;
      l.wrap.style.display = vis ? '' : 'none';
      if (!vis) return;
      l.wrap.style.opacity = (i === 0 ? 1 : sg.whip ? (t >= sg.t0 ? 1 : 0) : E.io(prog(t, sg.t0, fade))).toFixed(3);
      // Peitschenschwenk: neues Bild kommt von rechts, das alte geht nach links, beides mit Bewegungsunschaerfe
      let tx = 0, bl = 0;
      if (sg.whip && i > 0) { const e = E.out(prog(t, sg.t0, fade)); tx = (1 - e) * 55; bl = (1 - e) * 22; }
      if (nx && nx.sg.whip) { const e = E.io(prog(t, nx.sg.t0, nfade)); tx = -e * 45; bl = e * 22; }
      l.wrap.style.transform = tx ? `translateX(${tx.toFixed(2)}%)` : '';
      l.wrap.style.filter = bl > 0.4 ? `blur(${bl.toFixed(1)}px)` : '';
      let st = sg.map ? sg.map(t) : (sg.ss || 0) + (t - sg.t0) * (sg.speed || 1);
      st = clamp(st, 0, l.d - 1 / 30);
      const fi = st * 30, i0 = Math.floor(fi), f = fi - i0, last = Math.round(l.d * 30) - 1;
      setImg(l.a, frameUrl(l.use, Math.min(i0, last)));
      const slow = sg.map || (sg.speed || 1) !== 1;
      if (slow && f > 0.03) { setImg(l.b, frameUrl(l.use, Math.min(i0 + 1, last))); l.b.style.opacity = f.toFixed(3); }
      else l.b.style.opacity = 0;
      if (sg.cam) {
        const c = sg.cam(t), Wd = dw / c.f, Hd = Wd / l.fa;
        [l.a, l.b].forEach(im => { const s2 = im.style; s2.width = Wd.toFixed(1) + 'px'; s2.height = Hd.toFixed(1) + 'px'; s2.left = (dw / 2 - c.u * Wd).toFixed(1) + 'px'; s2.top = (dh / 2 - c.v * Hd).toFixed(1) + 'px'; s2.objectFit = 'fill'; });
      }
    });
  };
}
// Fenster im Neon-Stil (SVG foreignObject): Video im abgerundeten Rechteck, Glueh-Rahmen darueber.
function clipView(parent, segs, r0 = 26) {
  const g = G(parent);
  const shadow = rect(g, 0, 0, 10, 10, r0, 'fd', {}); shadow.setAttribute('fill', '#000'); shadow.style.display = '';
  const fo = el('foreignObject', {x: 0, y: 0, width: 10, height: 10}, g);
  const div = document.createElement('div'); div.style.cssText = 'position:relative;overflow:hidden;background:#05060a;width:10px;height:10px';
  fo.appendChild(div);
  const gl = G(g, {class: 'glow'}); const border = rect(gl, 0, 0, 10, 10, r0, 'ln', {});
  const upd = clipStack(div, segs);
  return {
    g, div, border,
    set(t, x, y, w, h, r, alpha, draw) {
      if (alpha <= 0.002) { g.style.display = 'none'; return; }
      g.style.display = ''; g.setAttribute('opacity', alpha.toFixed(3));
      [shadow, border].forEach(e => { e.setAttribute('x', x); e.setAttribute('y', y); e.setAttribute('width', w); e.setAttribute('height', h); e.setAttribute('rx', r); });
      fo.setAttribute('x', x); fo.setAttribute('y', y); fo.setAttribute('width', w); fo.setAttribute('height', h);
      div.style.width = w + 'px'; div.style.height = h + 'px'; div.style.borderRadius = r + 'px';
      D(border, draw == null ? 1 : draw); border.style.display = '';
      if (draw != null && draw <= 0.0004) border.style.display = 'none';
      upd(t);
    }
  };
}
// Rand-Bahn fuer das Maskottchen: gleichmaessig abgetastetes abgerundetes Rechteck (im Uhrzeigersinn)
function rrPath(x, y, w, h, r, off) {
  const R = r + off, X = x - off, Y = y - off, Wd = w + 2 * off, Hd = h + 2 * off, pts = [];
  const arc = (cx, cy, a0, a1) => { for (let i = 0; i <= 10; i++) { const a = a0 + (a1 - a0) * i / 10; pts.push([cx + R * Math.cos(a), cy + R * Math.sin(a)]); } };
  arc(X + R, Y + R, Math.PI, 1.5 * Math.PI); arc(X + Wd - R, Y + R, 1.5 * Math.PI, 2 * Math.PI);
  arc(X + Wd - R, Y + Hd - R, 0, 0.5 * Math.PI); arc(X + R, Y + Hd - R, 0.5 * Math.PI, Math.PI); pts.push(pts[0]);
  const cum = [0]; for (let i = 1; i < pts.length; i++) cum.push(cum[i - 1] + Math.hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]));
  const n = 240, out = [];
  for (let k = 0; k <= n; k++) { const d = cum[cum.length - 1] * k / n; let j = 1; while (j < cum.length - 1 && cum[j] < d) j++;
    const f = (d - cum[j - 1]) / Math.max(1e-6, cum[j] - cum[j - 1]); out.push([lerp(pts[j - 1][0], pts[j][0], f), lerp(pts[j - 1][1], pts[j][1], f)]); }
  return out;
}
function labelPill(parent, x, y, str, size = 13) {   // kleine Beschriftung mit dunklem Grund (auf Video lesbar)
  const g = G(parent), w = str.length * size * 0.62 + 20;
  const r = rect(g, x - w / 2, y - size * 1.0, w, size * 2.0, 8, 'l2', {}); r.setAttribute('fill', 'rgba(5,6,9,.72)'); r.style.display = ''; r.style.stroke = 'rgba(255,255,255,.55)';
  txt(g, x, y + size * 0.36, str, 'mono', size);
  return g;
}
// ---- Vollbild-Ebene (unter den Illustrationen) ----
const FS = [];
function fullscreen(o) { FS.push(o); return o; }   // o: {segs, tIn, tOut, fin, fout, dim(t), blur(t), text(t)}
