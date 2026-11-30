// lädt das Spiel über einen kleinen Webserver (damit Ton-Dateien per fetch gehen) und spielt mit dem Bot
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
const BOT = fs.readFileSync(__dirname + '/bot_core.js', 'utf8').match(/await p\.evaluate\(\(\) => \{\n      window\.__deaths = 0;[\s\S]*?\n    \}\);/)[0];
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 3, hasTouch: true });
  p.on('console', m => m.type() === 'error' && errs.push(m.text())); p.on('pageerror', e => errs.push('PAGEERR ' + e.message + '\n' + e.stack));
  await p.goto('http://127.0.0.1:' + port + '/');
  const shot = n => p.screenshot({ path: __dirname + '/' + n + '.png' });
  const st = () => p.evaluate(() => { const r = window.__rm, L = r.LV; return { dng: L.i + 1, next: L.next, killed: L.killed, total: L.total, done: L.done, t: Math.round(L.t), hero: r.H.lv, hp: Math.round(r.H.hp), max: r.H.maxHp, power: r.H.power, pots: r.H.pots, deaths: window.__deaths, foes: r.enemies.length, boss: Math.round(L.leader.hp / L.leader.maxHp * 100) }; });
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(400);
  const first = +(process.argv[2] || 0), lvl = +(process.argv[3] || 0);
  await p.evaluate(([first, lvl, cls]) => { const r = window.__rm; r.chooseCls(cls); if (first) r.prog.max = first; if (lvl) { r.gainXp(1); while (r.H.lv < lvl) r.gainXp(400); for (const sl of ['waffe', 'ruestung', 'helm', 'ring']) { const it = r.makeItem(lvl, 1, 0, sl); if (sl === 'waffe') it.type = r.CLS[cls].w[0]; r.H.bag.push(it); r.equip(it); } } const tp = r.H.tp; r.H.tal.str += Math.floor(tp / 2); r.H.tal.vit += tp - Math.floor(tp / 2); r.H.tp = 0; r.enterLevel(first); }, [first, lvl, process.argv[5] || 'ritter']);
  await p.waitForTimeout(2500);
  console.log('sounds', await p.evaluate(() => Object.keys(window.__rm.SND).length), 'loops', await p.evaluate(() => JSON.stringify(Object.fromEntries(Object.entries(window.__rm.loopCh).map(([k, v]) => [k, v && v.name + (v.s ? ' läuft' : ' lädt')])))), 'dpr', await p.evaluate(() => devicePixelRatio));
  await shot('v10_start');
  eval('(async () => {' + BOT + '})').call(this).catch(e => console.log('bot', e.message));
  await p.evaluate(BOT.replace(/^await p\.evaluate\(\(\) => \{/, '(() => {').replace(/\}\);$/, '})()'));
  // der Bot kann keine Hindernisse umlaufen: steckt er fest, wird er in die Mitte seines Raums gesetzt (nur im Test)
  await p.evaluate(() => { window.__unstuck = 0; let px = 0, py = 0, n = 0; setInterval(() => { const r = window.__rm, H = r.H; if (H.dead || !document.getElementById('inv').hidden) return; if (Math.hypot(H.x - px, H.y - py) < 40 && !r.enemies.some(e => !e.dead && e.aggro && Math.hypot(e.x - H.x, e.y - H.y) < 260)) { if (++n >= 4) { const R = r.roomAt(H.x, H.y); H.x = R.cx; H.y = R.cy + 30; n = 0; window.__unstuck++; } } else n = 0; px = H.x; py = H.y; }, 1000); });
  const max = +(process.argv[4] || 24);
  for (let i = 0; i < max; i++) { await p.waitForTimeout(10000); const s = await st(); if (i === 2) await shot('v10_fight'); if (s.done) { console.log('done', JSON.stringify(s)); break; } if (i % 4 === 3) console.log((10 + i * 10) + 's', JSON.stringify(s)); }
  await shot('v10_end'); console.log('end', JSON.stringify(await st()), 'fps', await p.evaluate(() => { let n = 0; const t0 = performance.now(); return new Promise(r => { const f = () => { n++; if (performance.now() - t0 > 1000) r(n); else requestAnimationFrame(f); }; f(); }); }));
  console.log('befreit:', await p.evaluate(() => window.__unstuck), 'erkundet:', await p.evaluate(() => window.__rm.LV.rooms.filter(R => R.seen).length + '/' + window.__rm.LV.rooms.length)); console.log('errors', errs.slice(0, 6)); await b.close(); srv.close();
})();
