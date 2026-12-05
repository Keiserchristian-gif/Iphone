// Spielstand: bleibt der Held über Neustarts erhalten, und holt die Sicherung ihn zurück, wenn der Hauptspeicher
// zurückgesetzt wird (ältere Fassung des Spiels schreibt ihr altes Format, Speicher gelöscht, Speicher beschädigt)?
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype');
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.json': 'application/json', '.webmanifest': 'application/manifest+json' };
const srv = http.createServer((q, r) => { let u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') u = '/index.html'; const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = []; let bad = 0;
  const ctx = await b.newContext({ viewport: { width: 390, height: 844 }, hasTouch: true, serviceWorkers: 'block' });
  const p = await ctx.newPage(); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  const K = 'runenmark-spieltest-v1', KB = 'runenmark-helden-v1';
  const st = () => p.evaluate(() => { const r = window.__rm; return { cls: r.H.cls, lv: r.H.lv, bag: r.H.bag.length, gold: r.H.gold, prog: r.prog.max, hinweis: (document.getElementById('rest') || {}).textContent || '', wahl: !document.getElementById('clsSel').hidden }; });
  const go = async () => { await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); };
  // Speicher von außen verändern: erst das Spiel verlassen (es speichert dabei noch einmal), dann auf einer leeren Seite derselben Adresse eingreifen
  const fremd = async (fn, arg) => { await p.goto('http://127.0.0.1:' + port + '/manifest.webmanifest'); await p.evaluate(fn, arg); };
  const start = async () => { await p.click('#start'); await p.waitForTimeout(450); await p.evaluate(() => { if (document.getElementById('clsSel').hidden) window.__rm.showLevels(); }); };
  const ok = (name, cond, info) => { if (!cond) bad++; console.log((cond ? 'ok   ' : 'FEHLER ') + name + (info ? ' ' + JSON.stringify(info) : '')); };
  const play = async (lv, n) => { await p.evaluate(() => { if (document.getElementById('levels').hidden) window.__rm.showLevels(); }); await p.click('#wmGo'); await p.waitForTimeout(1000); await p.evaluate(({ lv, n }) => { const r = window.__rm; while (r.H.lv < lv) r.gainXp(300); for (let i = 0; i < n; i++) r.takeItem(r.makeItem(5, i % 4)); r.H.gold = 111; }, { lv, n }); await p.waitForTimeout(5600); };
  await go(); await start(); await p.click('.clsc[data-c="ritter"]'); await p.click('#selGo'); await p.waitForTimeout(500); await play(9, 6); await p.evaluate(() => { window.__rm.prog.max = 5; }); await p.waitForTimeout(5600);
  await go(); let s = await st(); ok('Neustart: Krieger Stufe 9 mit Beute und 5 Dungeons', s.cls === 'ritter' && s.lv === 9 && s.bag === 6 && s.prog === 5 && !s.hinweis, s);
  await start(); await p.click('#wmTop [data-a="cls"]'); await p.waitForTimeout(300); await p.click('.clsc[data-c="magier"]'); await p.click('#selGo'); await p.waitForTimeout(500); await play(4, 3);
  await go(); s = await st(); ok('Neustart: Magier Stufe 4, Ritter bleibt gespeichert', s.cls === 'magier' && s.lv === 4 && s.bag === 3 && (await p.evaluate(K => JSON.parse(localStorage.getItem(K)).chars.ritter.lv, K)) === 9, s);
  // 1) eine ältere Fassung des Spiels überschreibt den Speicher in ihrem alten Format (ein Held, Stufe 1, ohne Beute), die Dungeons bleiben
  await fremd(K => { const d = JSON.parse(localStorage.getItem(K)); localStorage.setItem(K, JSON.stringify({ v: 1, lv: 1, xp: 0, gold: 0, eq: { waffe: null, ruestung: null, helm: null, ring: null }, bag: [], kills: 0, tal: { str: 0, vit: 0, dex: 0, luck: 0 }, tp: 0, uid: 1001, prog: d.prog, opt: d.opt, dv: 1, ov: 2 })); }, K);
  await go(); s = await st(); ok('Alte Fassung hat überschrieben: beide Helden kommen aus der Sicherung zurück', s.cls === 'magier' && s.lv === 4 && s.bag === 3 && /Krieger Stufe 9/.test(s.hinweis) && /Magier Stufe 4/.test(s.hinweis), s);
  await start(); s = await st(); ok(' … und es geht direkt zur Karte, nicht zur Heldenwahl', !s.wahl);
  await p.click('#wmTop [data-a="cls"]'); await p.waitForTimeout(300); await p.click('.clsc[data-c="ritter"]'); await p.click('#selGo'); await p.waitForTimeout(500); s = await st(); ok(' … Ritter hat Stufe 9 und seine Beute', s.lv === 9 && s.bag === 6, s);
  // 2) Held im Hauptspeicher auf Stufe 1 zurückgesetzt (neues Format)
  await p.waitForTimeout(300); await fremd(K => { const d = JSON.parse(localStorage.getItem(K)); d.chars.ritter = { lv: 1, xp: 0, gold: 0, eq: {}, bag: [], kills: 0, tal: {}, tp: 0 }; localStorage.setItem(K, JSON.stringify(d)); }, K);
  await go(); s = await st(); ok('Held im Speicher auf Stufe 1 gesetzt: wiederhergestellt', s.cls === 'ritter' && s.lv === 9 && s.bag === 6 && /Krieger Stufe 9/.test(s.hinweis), s);
  // 3) Hauptspeicher ganz gelöscht
  await fremd(K => localStorage.removeItem(K), K); await go(); s = await st(); ok('Hauptspeicher gelöscht: Helden und Dungeons wiederhergestellt', s.cls === 'ritter' && s.lv === 9 && s.prog === 5 && s.bag === 6 && !!s.hinweis, s);
  // 4) Hauptspeicher beschädigt
  await fremd(K => localStorage.setItem(K, '{kaputt'), K); await go(); s = await st(); ok('Hauptspeicher beschädigt: wiederhergestellt', s.lv === 9 && s.prog === 5, s);
  // 5) Sicherung sinkt nie: ein zurückgesetzter Held überschreibt sie auch nach längerem Spielen nicht
  await start(); await p.evaluate(() => { const r = window.__rm; r.H.lv = 1; r.H.bag.length = 0; r.H.eq.waffe = null; }); await p.evaluate(() => { if (document.getElementById('levels').hidden) window.__rm.showLevels(); }); await p.click('#wmGo'); await p.waitForTimeout(6200);
  ok('Sicherung behält den höheren Stand', (await p.evaluate(KB => JSON.parse(localStorage.getItem(KB)).ritter.lv, KB)) === 9);
  await go(); s = await st(); ok(' … und stellt ihn beim nächsten Start samt Beute wieder her', s.lv === 9 && s.bag === 6 && /Krieger Stufe 9/.test(s.hinweis), s);
  // 6) "Neu anfangen" löscht wirklich alles, auch die Sicherung
  await start(); await p.evaluate(() => { if (document.getElementById('levels').hidden) window.__rm.showLevels(); }); await p.click('#wmGo'); await p.waitForTimeout(800); await p.evaluate(() => window.__rm.openMenu('opt')); await p.waitForTimeout(300);
  const stand = await p.evaluate(() => [...document.querySelectorAll('#inv .hint')].pop().textContent); ok('Optionen zeigen den Stand der Fassung', /Stand [0-9a-f]{10} · Krieger Stufe 9 · 5 von 40/.test(stand), stand.slice(0, 60));
  await p.click('[data-a="reset"]'); await p.waitForTimeout(200); await p.click('[data-a="reset2"]'); await p.waitForTimeout(500);
  await go(); s = await st(); ok('Neu anfangen: Stufe 1, keine Dungeons, keine Wiederherstellung', s.lv === 1 && s.prog === 0 && !s.hinweis, s);
  console.log('errors', errs.slice(0, 5), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
