// Alte sichere Tasche wird übernommen, mitwachsende Set-Teile, seltenere Beute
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
  // vier Set-Teile + Schultern: fünf Teile, fünf Set-Plätze
  const n5 = await p.evaluate(() => { const r = window.__rm, H = r.H; const it = r.makeSetItem(H.lv, 'schulter'); H.bag.push(it); r.equip(it); H.bag.length = 0; return r.setInfo().n; });
  ok(n5 === 5, 'Schulterstück zählt als fünftes Set-Teil · ' + n5);
  // alter Spielstand mit sicherer Tasche: alles landet in der Tasche
  const mig = await p.evaluate(() => { const r = window.__rm, H = r.H; const d = JSON.parse(JSON.stringify(r.packHero())); delete d.tv; d.bag = []; d.stash = [0, 1, 2].map(() => r.makeItem(10, 0, 0, 'waffe')); const ids = d.stash.map(i => i.id); r.unpackHero(d); return { bag: H.bag.length, alle: ids.every(id => H.bag.some(b => b.id === id)) }; });
  ok(mig.bag >= 3 && mig.alle, 'sichere Tasche aus altem Stand wandert in die Tasche · ' + JSON.stringify(mig));
  ok(!errs.length, 'keine Fehler · ' + errs.slice(0, 3).join(' | '));
  await b.close(); srv.close(); console.log(bad ? bad + ' FEHLER' : 'alles ok'); process.exit(bad ? 1 : 0);
})();
