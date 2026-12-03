// Höhlen: in jedem Dungeon und jeder Ebene muss vom Eingang aus alles erreichbar sein (Räume, Truhen, Gegner, Schreine, Treppe),
// und es soll Rundwege geben. Prüft die begehbare Fläche als Raster (Flutfüllung ab dem Eingang).
// node hoehlen_check.js
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype'), FILE = ROOT + '/spieltest.html';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"></head><body>' + fs.readFileSync(FILE, 'utf8') + '</body></html>';
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 400, height: 300 } }); const errs = []; p.on('pageerror', e => errs.push(e.message));
  await p.goto('http://127.0.0.1:' + srv.address().port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  const res = await p.evaluate(() => { const r = window.__rm; r.prog.max = 37; r.chooseCls('ritter'); const out = [];
    for (let i = 0; i < r.LEVELS.length; i++) for (let fl = 0; fl < 3; fl++) {
      r.enterLevel(i, fl); const L = r.LV, C = L.cave; if (!C) continue;
      const seen = new Uint8Array(C.nx * C.ny), I = (x, y) => { const a = Math.floor((x - C.ox) / 20), c = Math.floor((y - C.oy) / 20); return c * C.nx + a; };
      const st = [I(L.rooms[0].cx, L.rooms[0].cy)]; seen[st[0]] = 1;
      while (st.length) { const n = st.pop(); for (const d of [1, -1, C.nx, -C.nx]) { const m = n + d; if (m >= 0 && m < seen.length && !seen[m] && C.m[m]) { seen[m] = 1; st.push(m); } } }
      const near = (x, y) => { for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) if (seen[I(x + dx * 20, y + dy * 20)]) return true; return false; };
      const bad = [];
      for (const R of L.rooms) if (!near(R.cx, R.cy)) bad.push('Raum ' + R.type);
      for (const c of L.chests) if (!near(c.x, c.y)) bad.push('Truhe');
      for (const e of r.enemies) if (!near(e.x, e.y)) bad.push('Gegner ' + e.kind);
      for (const o of L.props) if (o.brk && !near(o.x, o.y)) bad.push('Kiste ' + o.n);
      /* Rundwege: Zyklen im Raster der Räume grob zählen über Euler: Kanten - Knoten + 1 ist zu ungenau, daher: Räume mit >2 Nachbarn plus Nebenhöhlen mit 2 Verbindungen */
      const loops = L.rects.filter(q => q.cav && q.links.length > 1).length + L.rooms.reduce((s, R) => s + Math.max(0, (R.adj || []).length - 1), 0) - L.rooms.length + 1;
      out.push({ i, fl, bad: [...new Set(bad)], cav: L.rects.filter(q => q.cav).length, loops });
    }
    return out; });
  let fail = 0; for (const x of res) { if (x.bad.length) fail++; if (x.bad.length || x.fl === 0) console.log((x.bad.length ? 'FEHLER ' : 'ok   ') + 'Dungeon ' + (x.i + 1) + ' Ebene ' + (x.fl + 1) + ' · Nebenhöhlen ' + x.cav + ' · Rundwege ' + x.loops + (x.bad.length ? ' · unerreichbar: ' + x.bad.join(', ') : '')); }
  console.log(res.length + ' Höhlen geprüft, ' + fail + ' mit Fehlern; errors', errs.slice(0, 3)); await b.close(); srv.close(); process.exit(fail || errs.length ? 1 : 0);
})();
