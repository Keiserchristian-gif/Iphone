// Sichere Tasche, mitwachsende Set-Teile, seltenere Beute
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype', OUT = process.argv[2] || __dirname;
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{margin:0;font:14px system-ui}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.glb': 'model/gltf-binary' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
let bad = 0; const ok = (c, m) => { console.log((c ? 'ok   ' : 'FEHL ') + m); if (!c) bad++; };
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  // Beutemenge: 400 normale Gegner
  await p.evaluate(() => { const r = window.__rm, H = r.H; r.chooseCls('jaeger'); r.prog.max = 9; while (H.lv < 15) r.gainXp(1e5); r.enterLevel(3); });
  const rate = await p.evaluate(() => { const r = window.__rm, H = r.H; r.loot.length = 0; r.enemies.length = 0; for (let i = 0; i < 400; i++) { const e = r.spawnEnemy('skel', H.x + 300, H.y, 15, false); r.kill(e); } return r.loot.filter(l => l.t === 'item').length; });
  ok(rate < 40 && rate > 5, 'normale Gegner lassen selten Beute fallen · ' + rate + ' Teile aus 400');
  // Set-Teile wachsen mit
  const st = await p.evaluate(() => { const r = window.__rm, H = r.H; const it = r.makeSetItem(5, 'helm'); H.bag.push(it); r.equip(it); const a = r.itemStats(it).score; while (H.lv < 30) r.gainXp(1e6); r.H.bag.length = 0; const b2 = r.itemStats(it).score; return { a, b: b2, lv: H.lv, il: it.ilvl }; });
  ok(st.b > st.a * 2, 'Set-Teil wächst mit der Stufe mit · ' + JSON.stringify(st));
  // vier Set-Teile: ein etwas besserer Helm ohne Set gilt nicht als Verbesserung
  const up = await p.evaluate(() => { const r = window.__rm, H = r.H; for (const k of ['ruestung', 'beine', 'stiefel']) { const it = r.makeSetItem(H.lv, k); H.bag.push(it); r.equip(it); } const n = r.setInfo().n; const x = r.makeItem(H.lv + 2, 4, 0, 'helm', 4); x.r = 4; const y = r.makeItem(H.lv + 2, 5, 0, 'helm', 5); y.r = 5; return { n, leg: r.isUpgrade(x), myth: r.isUpgrade(y) }; });
  ok(up.n === 4 && !up.leg, 'volles Set wird nicht für ein legendäres Einzelteil aufgegeben · ' + JSON.stringify(up));
  // sichere Tasche
  await p.evaluate(() => { const r = window.__rm, H = r.H; for (const k of ['waffe', 'ring']) { const g = r.makeItem(H.lv + 2, 5, 0, k, 5); g.r = 5; H.bag.push(g); r.equip(g); } H.bag.length = 0; H.stash.length = 0; for (let i = 0; i < 6; i++) { const it = r.makeItem(10, 0, 0, i < 3 ? 'waffe' : 'ring'); it.r = 0; H.bag.push(it); } document.getElementById('levels').hidden = true; r.openMenu('eq'); });
  await p.waitForTimeout(300);
  const ids = await p.evaluate(() => window.__rm.H.bag.filter(i => i.slot === 'waffe').map(i => i.id));
  for (const id of ids) { await p.click('.bag:not(.safe) .slot[data-id="' + id + '"]'); await p.waitForTimeout(120); await p.click('button[data-a="safe"]'); await p.waitForTimeout(120); }
  let s1 = await p.evaluate(() => ({ bag: window.__rm.H.bag.length, stash: window.__rm.H.stash.length }));
  ok(s1.bag === 3 && s1.stash === 3, 'drei Waffen in die sichere Tasche gelegt · ' + JSON.stringify(s1));
  await p.evaluate(() => document.querySelector('.slot[data-id]') && 0); await p.screenshot({ path: OUT + '/stash_eq.png', fullPage: false });
  await p.evaluate(() => document.getElementById('inv').scrollTo(0, 99999)); await p.waitForTimeout(200); await p.screenshot({ path: OUT + '/stash_unten.png' });
  await p.click('button[data-a="junk"]'); await p.waitForTimeout(150);
  s1 = await p.evaluate(() => ({ bag: window.__rm.H.bag.length, stash: window.__rm.H.stash.length }));
  ok(s1.bag === 0 && s1.stash === 3, 'Schwächeres verkaufen lässt die sichere Tasche in Ruhe · ' + JSON.stringify(s1));
  // aus der sicheren Tasche anlegen und zurück in die Tasche
  const eq = await p.evaluate(() => { const r = window.__rm, H = r.H, it = H.stash[0], old = H.eq.waffe; r.equip(it); return { on: H.eq.waffe === it, stash: H.stash.length, oldInBag: H.bag.includes(old) }; });
  ok(eq.on && eq.stash === 2 && eq.oldInBag, 'aus der sicheren Tasche anlegen · ' + JSON.stringify(eq));
  // Speichern und Neuladen
  await p.evaluate(() => window.__rm.closeInv());
  await p.waitForTimeout(400); await p.reload(); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(400);
  const after = await p.evaluate(() => ({ cls: window.__rm.H.cls, stash: (window.__rm.H.stash || []).length }));
  ok(after.stash === 2, 'sichere Tasche bleibt nach Neuladen erhalten · ' + JSON.stringify(after));
  ok(!errs.length, 'keine Fehler · ' + errs.slice(0, 3).join(' | '));
  await b.close(); srv.close(); console.log(bad ? bad + ' FEHLER' : 'alles ok'); process.exit(bad ? 1 : 0);
})();
