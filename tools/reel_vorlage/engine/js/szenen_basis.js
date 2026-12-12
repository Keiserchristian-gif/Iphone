// ===== Szenenbibliothek (themenunabhaengig): wird aus THEMA.szenen gebaut =====
// Jede Szene: {id, typ, beat (erster Beat der Szene), titel: [zeile1, zeile2], daten: {...}, anker: [...]}
// anker: Liste {beat, wort[, off]}: Zeitpunkt = Beginn des Worts im Beat (Karaoke-Wortzeit); ohne Anker gleichmaessig ueber die Szene.
// Typen: stichwort, liste, karten_ab, schleife, diagramm, figur, handy, ebenen, clip
(function () {
  const TH = window.THEMA; if (!TH || !TH.szenen) return;
  const ACC = '#ff6a2b';
  const tAnk = (s, a, i, n) => a ? W(a.beat, a.wort, a.off || 0) - 0.05 : s.t0 + 0.7 + (s.t1 - s.t0 - 1.3) * (i + 0.5) / Math.max(1, n);
  const style = (e, css) => { e.setAttribute('style', css); return e; };
  const check = (p, x, y) => { const c = G(p); T(c, x, y, 1, 0); const k = path(c, 'M-8 0 L-2 7 L9 -8', 'ln', {}); k.style.stroke = ACC; k.style.strokeWidth = 3.2; return {g: c, k}; };
  const card = (g, x, y, w, h, r = 22) => { const c = rect(g, x, y, w, h, r, 'ln fd', {}); c.style.display = ''; return c; };

  const TYP = {
    stichwort(g, s, d, an) {                       // grosses Stichwort im Ring
      const ring = circ(g, 270, 420, 150, 'ln glow', {}); const ring2 = circ(g, 270, 420, 176, 'l3', {});
      const w = txt(g, 0, 18, d.wort, 'mont', d.wort.length > 7 ? 44 : 58); const u = txt(g, 270, 492, d.unter || '', 'mono', 15);
      const t = tAnk(s, an[0], 0, 1);
      cues(s.id, [{t, at: [380, 385], el: w, w: an[0] ? [an[0].beat, an[0].wort] : null, dep: s.t0}], {start: s.t0, end: s.t1});
      ev(s.t0 + 0.3, 'pop'); ev(t, 'tick');
      return (t2, lt) => { D(ring, E.out(prog(lt, 0.1, 0.8))); D(ring2, E.out(prog(lt, 0.3, 1.0))); const k = spring(t2, s.t0 + 0.35, 14, 0.5); T(w, 270, 420, k); O(w, prog(lt, 0.3, 0.2)); O(u, prog(lt, 0.9, 0.4)); };
    },
    liste(g, s, d, an) {                           // Checklisten-Karte
      const n = d.punkte.length, X = 60, Y = 222, Wd = 420, Ht = 96 + n * 70;
      const c = card(g, X, Y, Wd, Ht); const head = txt(g, 270, Y + 52, d.kopf || '', 'mont', 26);
      const ru = line(g, X + 40, Y + 74, X + Wd - 40, Y + 74, 'l2', {});
      const rows = d.punkte.map((p, i) => { const y = Y + 128 + i * 70; const bx = circ(g, X + 52, y, 19, 'l2', {}); const ck = check(g, X + 52, y);
        const tx = txt(g, X + 90, y + 8, p, 'mont', 22, 'start'); return {y, bx, ck, tx, t: tAnk(s, an[i], i, n)}; });
      cues(s.id, rows.map((r, i) => ({t: r.t, at: [X + 6, r.y], el: r.ck.g, w: an[i] ? [an[i].beat, an[i].wort] : null})), {start: s.t0, end: s.t1});
      rows.forEach(r => ev(r.t, 'pop')); ev(s.t0 + 0.3, 'pop');
      return (t, lt) => { const e = E.out(prog(lt, 0, 0.5)); O(c, e); O(head, prog(lt, 0.2, 0.3)); D(ru, prog(lt, 0.3, 0.5));
        rows.forEach(r => { O(r.bx, prog(t, r.t - 0.25, 0.2)); O(r.tx, prog(t, r.t - 0.25, 0.25)); const k = prog(t, r.t, 0.3); D(r.ck.k, k); r.ck.g.setAttribute('opacity', k > 0 ? 1 : 0);
          r.tx.style.fill = t >= r.t ? '#f4f5f7' : '#80858f'; }); };
    },
    karten_ab(g, s, d, an) {                       // zwei Karten, umdrehen, eine leuchtet
      const mk = (cx, lab, txtv) => { const cg = G(g); const back = card(cg, -90, -130, 180, 260, 20); const q = txt(cg, 0, 22, lab, 'mont', 80); const front = G(cg);
        const fr = rect(front, -90, -130, 180, 260, 20, 'ln fd', {}); fr.style.display = ''; const l = txt(front, 0, -8, txtv, 'mont', txtv.length > 10 ? 19 : 24); const sub = txt(front, 0, 46, lab, 'mono', 18);
        return {cg, back, q, front, fr, cx}; };
      const A = mk(150, 'A', d.a), B = mk(390, 'B', d.b);
      const tA = tAnk(s, an[0], 0, 3), tB = tAnk(s, an[1], 1, 3), tW = tAnk(s, an[2], 2, 3), win = d.gewinner === 'a' ? A : B, los = win === A ? B : A;
      cues(s.id, [{t: tA, at: [150, 296], el: A.cg, w: an[0] ? [an[0].beat, an[0].wort] : null}, {t: tB, at: [390, 296], el: B.cg, w: an[1] ? [an[1].beat, an[1].wort] : null},
                  {t: tW, at: [win.cx, 296], el: win.cg, w: an[2] ? [an[2].beat, an[2].wort] : null}], {start: s.t0, end: s.t1});
      ev(tA, 'pop'); ev(tB, 'pop'); ev(tW, 'chime');
      return (t, lt) => [[A, tA], [B, tB]].forEach(([k, tt]) => {
        const e = spring(t, s.t0 + 0.2 + (k === B ? 0.15 : 0), 14, 0.55); const fl = E.io(prog(t, tt, 0.5)); const sx = Math.abs(Math.cos(Math.PI * fl)); const front = fl > 0.5;
        const w = t >= tW ? (k === win ? 1 : 0) : 0; const dim = t >= tW && k === los ? 0.3 : 1;
        T(k.cg, k.cx, 440, e * (1 + 0.06 * w), 0); k.cg.setAttribute('transform', k.cg.getAttribute('transform') + ` scale(${sx.toFixed(3)} 1)`);
        k.back.style.display = front ? 'none' : ''; k.q.style.display = front ? 'none' : ''; k.front.style.display = front ? '' : 'none'; k.cg.setAttribute('opacity', (clamp(e) * dim).toFixed(3));
        k.fr.style.stroke = w ? ACC : ''; k.cg.setAttribute('class', w ? 'glowa' : 'glow'); });
    },
    schleife(g, s, d, an) {                        // Rundkurs mit nummerierten Toren, Maskottchen fliegt eine Runde
      const n = d.tore || 4, pe = path(g, 'M 270 300 C 420 300 470 400 440 470 C 410 560 290 590 220 570 C 90 540 60 440 110 370 C 150 315 210 300 270 300 Z', 'ln glow', {});
      const pts = ptsOf(pe, 300); const gates = [];
      for (let i = 0; i < n; i++) { const u = (i + 0.5) / n, p = ptAt(pts, u), q = ptAt(pts, u + 0.01), a = Math.atan2(q[1] - p[1], q[0] - p[0]);
        const gg = G(g); T(gg, p[0], p[1], 1, a * 180 / Math.PI + 90); const bar = line(gg, -22, 0, 22, 0, 'ln', {}); bar.style.strokeWidth = 5;
        const lb = G(g); circ(lb, 0, 0, 13, 'ln fd', {}); txt(lb, 0, 5, String(i + 1), 'mono', 14); T(lb, p[0] + (p[0] < 270 ? -30 : 30), p[1], 1, 0); gates.push({gg, bar, lb, u}); }
      const t0 = s.t0 + 0.9, t1 = s.t1 - 0.2;
      gates.forEach((gt, i) => { gt.t = an[i] ? W(an[i].beat, an[i].wort, an[i].off || 0) : lerp(t0, t1, (i + 0.5) / n); });
      const tr = (t) => { const f = []; gates.forEach(gt => f.push([gt.t, gt.u])); f.unshift([t0, 0]); f.push([t1, 1]); for (let i = 1; i < f.length; i++) if (t <= f[i][0]) return lerp(f[i - 1][1], f[i][1], prog(t, f[i - 1][0], f[i][0] - f[i - 1][0])); return 1; };
      go(s.t0 + 0.1, t0, ptAt(pts, 0), {arc: 30}); fly(t0, t1, u => ptAt(pts, tr(lerp(t0, t1, u))), E.lin);
      gates.forEach(gt => ev(gt.t, 'tick')); ev(s.t0 + 0.3, 'pop');
      return (t, lt) => { D(pe, E.out(prog(lt, 0.1, 0.9))); gates.forEach((gt, i) => { const k = spring(t, s.t0 + 0.5 + i * 0.12, 16, 0.5); gt.gg.setAttribute('opacity', clamp(k)); gt.lb.setAttribute('opacity', clamp(k));
        const on = t > gt.t, fl = 1 - clamp((t - gt.t) / 0.5); gt.bar.style.stroke = on ? `rgb(${Math.round(lerp(227, 255, fl))},${Math.round(lerp(229, 106, fl))},${Math.round(lerp(234, 43, fl))})` : ''; }); };
    },
    diagramm(g, s, d, an) {                        // Achsen, steigende Kurve, Fragezeichen
      const ax = path(g, 'M 80 620 L 80 250 M 80 620 L 480 620', 'l2', {}); const cv = path(g, 'M 80 600 C 180 590 220 520 290 450 C 350 390 400 340 460 290', 'ln glow', {});
      const pts = ptsOf(cv, 200); const lx = txt(g, 480, 648, d.x || 'zeit', 'mono', 13, 'end'), ly = txt(g, 70, 250, d.y || '', 'mono', 13, 'end');
      const q = G(g); circ(q, 0, 0, 26, 'ln fd', {}); txt(q, 0, 14, '?', 'mont', 40); const t = tAnk(s, an[0], 0, 1);
      const p1 = ptAt(pts, 1.0); T(q, p1[0], p1[1] - 6, 1, 0);
      go(s.t0 + 0.1, s.t0 + 1.0, ptAt(pts, 0), {arc: -30}); fly(s.t0 + 1.0, t, u => ptAt(pts, u * 0.985), E.io);
      cues(s.id, [{t: t + 0.1, at: [p1[0] - 56, p1[1] - 60], el: q, w: an[0] ? [an[0].beat, an[0].wort] : null, dep: t}], {start: t, end: s.t1});
      ev(s.t0 + 0.3, 'pop'); ev(t + 0.1, 'chime', 0.5);
      return (t2, lt) => { D(ax, prog(lt, 0, 0.6)); D(cv, E.io(prog(t2, s.t0 + 1.0, t - s.t0 - 1.0 > 0.4 ? t - s.t0 - 1.0 : 0.5))); O(lx, prog(lt, 0.4, 0.4)); O(ly, prog(lt, 0.4, 0.4));
        const k = spring(t2, t + 0.1, 13, 0.5); q.setAttribute('opacity', clamp(k)); T(q, p1[0], p1[1] - 6, Math.max(k, 0.01)); };
    },
    figur(g, s, d, an) {                           // Silhouette im Scheinwerfer, Stichpunkte darunter
      const cone = path(g, 'M 262 230 L 278 230 L 400 600 L 140 600 Z', 'fs', {}); cone.style.display = '';
      const fig = G(g); circ(fig, 270, 430, 30, 'ln', {}).style.stroke = '#aeb2ba'; const body = path(fig, 'M 220 560 C 220 490 245 470 270 470 C 295 470 320 490 320 560 Z', 'l2', {}); body.style.fill = 'rgba(255,255,255,.1)';
      const n = d.punkte.length; const chips = d.punkte.map((p, i) => { const x = 270 + (i - (n - 1) / 2) * 150; const c = chip(g, x, 640, p, 13); return {c, x, t: tAnk(s, an[i], i, n)}; });
      cues(s.id, chips.map((c, i) => ({t: c.t, at: [c.x, 600], el: c.c, w: an[i] ? [an[i].beat, an[i].wort] : null})), {start: s.t0, end: s.t1});
      chips.forEach(c => ev(c.t, 'pop')); ev(s.t0 + 0.3, 'pop');
      return (t, lt) => { O(cone, E.out(prog(lt, 0.1, 0.6)) * 0.9); fig.setAttribute('opacity', E.out(prog(lt, 0.3, 0.6)).toFixed(3));
        chips.forEach(c => c.c.setAttribute('opacity', (0.25 + 0.75 * (t >= c.t - 0.05 ? 1 : 0)) * prog(lt, 0.5, 0.3))); };
    },
    handy(g, s, d, an) {                           // Handy-Mockup mit erscheinenden Zeilen
      const ph = rect(g, 170, 200, 200, 440, 30, 'ln fd glow', {}); ph.style.display = ''; const nt = rect(g, 240, 212, 60, 8, 4, 'l2', {});
      const n = d.zeilen.length; const rows = d.zeilen.map((z, i) => { const y = 270 + i * 64; const r = rect(g, 188, y, 164, 48, 12, 'l2', {}); const tx = txt(g, 270, y + 30, z, 'mono', 13); return {r, tx, y, t: tAnk(s, an[i], i, n)}; });
      cues(s.id, rows.map((r, i) => ({t: r.t, at: [392, r.y + 24], el: r.r, w: an[i] ? [an[i].beat, an[i].wort] : null})), {start: s.t0, end: s.t1});
      rows.forEach(r => ev(r.t, 'pop')); ev(s.t0 + 0.3, 'pop');
      return (t, lt) => { const e = E.out(prog(lt, 0, 0.5)); O(ph, e); O(nt, e); rows.forEach(r => { const k = spring(t, r.t, 14, 0.55); r.r.setAttribute('opacity', clamp(k)); r.tx.setAttribute('opacity', clamp(k)); r.r.style.stroke = t >= r.t && t < r.t + 0.5 ? ACC : ''; }); };
    },
    ebenen(g, s, d, an) {                          // gestapelte Ebenen mit Beschriftung
      const n = d.ebenen.length; const ls = d.ebenen.map((lab, i) => { const y = 280 + i * 100; const p = path(g, `M 270 ${y} L 440 ${y + 50} L 270 ${y + 100} L 100 ${y + 50} Z`, 'ln', {}); p.style.fill = 'rgba(255,255,255,.06)'; p.style.display = '';
        const l = chip(g, 270, y + 50, lab, 13); return {p, l, y, t: tAnk(s, an[i], i, n)}; });
      cues(s.id, ls.map((l, i) => ({t: l.t, at: [270, l.y + 102], el: l.l, w: an[i] ? [an[i].beat, an[i].wort] : null})), {start: s.t0, end: s.t1});
      ls.forEach(l => ev(l.t, 'pop')); ev(s.t0 + 0.3, 'pop');
      return (t, lt) => ls.forEach(l => { const k = spring(t, l.t - 0.1, 14, 0.55); l.p.style.opacity = clamp(k); T(l.l, 0, 0, 1); l.l.setAttribute('opacity', clamp(k)); l.p.style.stroke = t >= l.t && t < l.t + 0.7 ? ACC : ''; });
    },
    clip(g, s, d, an) {                            // Vollbild-Clip (Ingame-Aufnahme), Quelle aus clips_quellen
      const use = useClip('c_' + s.id, d.quelle, 1080, 1920, {p916: true, grade: d.grade || ''});
      const t1 = s.t1; fullscreen({scene: s, tIn: s.t0, tOut: t1, fin: 0.3, fout: 0.3, whipIn: true, whipOut: true,
        segs: [{use, t0: s.t0, ss: d.start != null ? d.start : 0.5, speed: d.tempo || 1}], dim: t => 0, text: t => 1});
      const pill = d.ort ? labelPill(g, 270, 668, d.ort, 13) : null; ev(s.t0 - 0.1, 'whip');
      go(s.t0 + 0.1, s.t0 + 0.8, [486, 250], {arc: -30});
      return (t, lt) => { if (pill) O(pill, prog(lt, 0.4, 0.3)); };
    },
  };

  TH.szenen.forEach(sc => {
    const f = TYP[sc.typ]; if (!f) throw new Error('Unbekannter Szenentyp: ' + sc.typ + ' (Szene ' + sc.id + ')');
    scene({id: sc.id, b0: sc.beat, title: sc.titel, init(g, s) { return f(g, s, sc.daten || {}, sc.anker || []); }});
  });
})();
