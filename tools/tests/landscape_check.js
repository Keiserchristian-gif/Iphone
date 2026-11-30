// Prüft das Querformat: Weltkarte neben der Infokarte, Menü zweispaltig, nichts ragt aus dem Bild. Hochformat als Gegenprobe.
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype');
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
const VP = { quer_browser: [741, 342], quer_niedrig: [667, 310], quer_gross: [844, 390], quer_klein: [667, 375], quer_max: [932, 430], hoch: [390, 844] };
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = []; let bad = 0;
  const ok = (name, cond, info) => { if (!cond) bad++; console.log((cond ? 'ok   ' : 'FEHLER ') + name + (info !== undefined ? ' ' + JSON.stringify(info) : '')); };
  for (const [k, [w, h]] of Object.entries(VP)) {
    const land = w > h, p = await b.newPage({ viewport: { width: w, height: h }, deviceScaleFactor: 1, hasTouch: true });
    p.on('pageerror', e => errs.push(k + ' PAGEERR ' + e.message));
    const box = sel => p.evaluate(sel => { const e = document.querySelector(sel); if (!e) return null; const r = e.getBoundingClientRect(); return { x: r.left, y: r.top, r: r.right, b: r.bottom, w: r.width, h: r.height }; }, sel);
    await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
    const st = await box('#start'); ok(k + ' Startknopf sichtbar', st && st.b <= h && st.y >= 0, st && Math.round(st.b));
    await p.click('#start'); await p.waitForTimeout(400);
    const c0 = await box('.clsc[data-c="ritter"]'), c1 = await box('.clsc[data-c="jaeger"]');
    ok(k + ' Charakterwahl ' + (land ? 'zweispaltig' : 'einspaltig'), land ? Math.abs(c0.y - c1.y) < 2 && c1.x > c0.r : c1.y > c0.b - 2);
    await p.evaluate(() => { const r = window.__rm; r.prog.max = 37; r.chooseCls('magier'); });
    await p.waitForTimeout(900);
    // Weltkarte: jeder wählbare Knoten liegt nach dem Antippen frei (nicht unter Karte oder Kopfzeile)
    let cov = 0;
    for (const i of [0, 1, 9, 20, 30, 37]) {
      await p.evaluate(i => { document.querySelector('.wn[data-i="' + i + '"]').click(); }, i); await p.waitForTimeout(700);
      const n = await box('.wn[data-i="' + i + '"]'), cd = await box('#wmCard');
      const cx = (n.x + n.r) / 2, cy = (n.y + n.b) / 2;
      const under = cx > cd.x && cx < cd.r && cy > cd.y && cy < cd.b, off = cx < 0 || cx > w || cy < 40 || cy > h;
      if (under || off) { cov++; console.log('   Knoten', i + 1, { cx: Math.round(cx), cy: Math.round(cy), under, off }); }
    }
    ok(k + ' Weltkarte: gewählte Dungeons frei sichtbar', cov === 0);
    const cd = await box('#wmCard'), go = await box('#wmGo');
    ok(k + ' Infokarte im Bild, Betreten-Knopf sichtbar', cd.x >= 0 && cd.r <= w + 1 && go.b <= h && go.y >= 0, { x: Math.round(cd.x), r: Math.round(cd.r) });
    if (land) {
      ok(k + ' Infokarte steht rechts neben der Karte', cd.x > w * .45 && cd.h > h * .8);
      const sc = await box('#wmScroll'), zo = await box('#wmZoom'), held = await box('#wmTop [data-a="cls"]'), menu = await box('#wmTop [data-a="menu"]'), info = await p.evaluate(() => { const e = document.querySelector('.wmInfo'); return e.scrollHeight - e.clientHeight; });
      ok(k + ' Karte schließt lückenlos an die Seitenleiste an', Math.abs(sc.r - cd.x) <= 1 && cd.y <= 0 && cd.b >= h - 1 && cd.r >= w - 1, { kartenrand: Math.round(sc.r), leiste: Math.round(cd.x) });
      ok(k + ' Held/Menü in der Seitenleiste, Zoom-Knopf auf der Karte', held.x >= cd.x && menu.r <= w && menu.b < go.y && zo && zo.w > 30 && zo.r < cd.x);
      ok(k + ' Dungeon-Info passt ohne Blättern', info <= 2, { rest: info });
    } else ok(k + ' Zoom-Knopf nur oben in der Leiste', (await box('#wmZoom')).w === 0);
    await p.evaluate(() => { const r = window.__rm; r.enterLevel(3); r.H.inv = 9999; for (let i = 0; i < 20; i++) r.takeItem(r.makeItem(3 + i % 4, i % 5)); });
    await p.waitForTimeout(1200);
    const pad = await box('#pad'), tr = await box('#tr'), stack = await box('#stack'), q = await box('#quest'), mini = await box('#mini');
    ok(k + ' Knöpfe und Karte im Bild', pad.r <= w + 1 && pad.b <= h + 1 && tr.r <= w + 1 && tr.y >= 0);
    const hit = await p.evaluate(() => { const R = e => e.getBoundingClientRect(), fix = ['mini', 'bag', 'pause', 'tl'].map(id => document.getElementById(id)).filter(Boolean), out = []; for (const a of document.querySelectorAll('#pad .act')) { const r = R(a); if (r.top < 0 || r.left < 0) out.push(a.id + ' ragt hinaus'); for (const f of fix) { const q = R(f); if (r.left < q.right - 2 && r.right > q.left + 2 && r.top < q.bottom - 2 && r.bottom > q.top + 2) out.push(a.id + ' über ' + f.id); } } return out; });
    ok(k + ' Fähigkeiten überdecken weder Minikarte noch Knöpfe', hit.length === 0, hit.length ? hit : undefined);
    if (land) { ok(k + ' Aufgabe steht links neben der Karte', q.r <= mini.x + 1 && q.y < 40, { qr: Math.round(q.r), mx: Math.round(mini.x) }); ok(k + ' Hinweise links, Mitte frei', stack.x < 40 && stack.r < w * .55, { r: Math.round(stack.r) }); ok(k + ' Aufgabe und Knöpfe überschneiden sich nicht', q.b <= pad.y + 1 || q.r <= pad.x + 1); }
    for (const t of ['dng', 'eq', 'held', 'opt']) {
      await p.evaluate(t => { window.__rm.closeInv(); window.__rm.openMenu(t); }, t); await p.waitForTimeout(350);
      const top = await box('.mtop'), body = await box('.mbody'), foot = await box('.mfoot .big'), sx = await p.evaluate(() => { const e = document.querySelector('.mbody'), i = document.getElementById('inv'); return { ow: e.scrollWidth - e.clientWidth, sh: e.scrollHeight, ch: e.clientHeight, iw: i.scrollWidth - i.clientWidth, tabs: [...document.querySelectorAll('.tab')].every(t => { const r = t.getBoundingClientRect(); return r.top >= 0 && r.bottom <= innerHeight && r.width > 40; }) }; });
      if (land) ok(k + ' Menü ' + t + ': zwei Spalten, Inhalt blättert rechts', body.x > top.r - 1 && body.h > h * .85 && foot.b <= h && foot.r <= body.x && sx.tabs && sx.ow <= 1 && sx.iw <= 1, { bodyH: Math.round(body.h), ow: sx.ow });
      else ok(k + ' Menü ' + t + ': eine Spalte', body.y >= top.b - 1 && Math.abs(body.x - top.x) < 40 && sx.ow <= 1 && sx.iw <= 1 && sx.tabs);
    }
    if (land) { // Blättern im rechten Bereich funktioniert, linke Spalte bleibt stehen
      await p.evaluate(() => { window.__rm.closeInv(); window.__rm.openMenu('held'); }); await p.waitForTimeout(300);
      const r = await p.evaluate(() => { const e = document.querySelector('.mbody'), t0 = document.querySelector('.mtop').getBoundingClientRect().top; e.scrollTop = 400; return { st: e.scrollTop, moved: document.querySelector('.mtop').getBoundingClientRect().top - t0 }; });
      ok(k + ' Menü: rechts blättert, links bleibt stehen', r.st > 50 && r.moved === 0, r);
    }
    await p.evaluate(() => { const r = window.__rm; r.closeInv(); r.LV.killed = 41; r.LV.total = 53; r.LV.gold = 240; r.LV.t = 384; r.LV.rec = true; r.showResult(); }); await p.waitForTimeout(300);
    const rb = await p.evaluate(() => [...document.querySelectorAll('#result button, #result h1')].filter(e => e.offsetParent).every(e => { const r = e.getBoundingClientRect(); return r.top >= 0 && r.bottom <= innerHeight && r.left >= 0 && r.right <= innerWidth; }));
    ok(k + ' Geschafft-Bildschirm: Überschrift und alle Knöpfe im Bild', rb);
    await p.screenshot({ path: __dirname + '/land_' + k + '.png' });
    await p.close();
  }
  // Drehen im laufenden Spiel: Karte ordnet sich neu
  const p = await b.newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 1, hasTouch: true });
  p.on('pageerror', e => errs.push('dreh PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(300); await p.evaluate(() => { const r = window.__rm; r.prog.max = 20; r.chooseCls('ritter'); }); await p.waitForTimeout(700);
  await p.evaluate(() => document.querySelector('.wn[data-i="14"]').click()); await p.waitForTimeout(600);
  await p.setViewportSize({ width: 844, height: 390 }); await p.waitForTimeout(900);
  const n = await p.evaluate(() => { const r = document.querySelector('.wn[data-i="14"]').getBoundingClientRect(), c = document.getElementById('wmCard').getBoundingClientRect(); return { cx: (r.left + r.right) / 2, cy: (r.top + r.bottom) / 2, cl: c.left }; });
  ok('Drehen: gewählter Dungeon bleibt sichtbar', n.cx > 0 && n.cx < n.cl && n.cy > 40 && n.cy < 390, { cx: Math.round(n.cx), cy: Math.round(n.cy) });
  await p.setViewportSize({ width: 390, height: 844 }); await p.waitForTimeout(900);
  const n2 = await p.evaluate(() => { const r = document.querySelector('.wn[data-i="14"]').getBoundingClientRect(), c = document.getElementById('wmCard').getBoundingClientRect(); return { cy: (r.top + r.bottom) / 2, ct: c.top }; });
  ok('Zurückdrehen: gewählter Dungeon über der Infokarte', n2.cy > 60 && n2.cy < n2.ct, { cy: Math.round(n2.cy), ct: Math.round(n2.ct) });
  console.log('errors', errs, bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
