// Verheerer: Gegner mit violetten Flächenangriffen. Prüft Verteilung je Schwierigkeit, Schaden beim Stehenbleiben,
// Ausweichen per Rolle und dass Treffer den Angriff nicht abbrechen. Bilder: dread_*.png
// node dread_check.js
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype'), FILE = ROOT + '/spieltest.html';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 844, height: 390 }, deviceScaleFactor: 2 }); const errs = []; p.on('pageerror', e => errs.push(e.message));
  await p.goto('http://127.0.0.1:' + srv.address().port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  let bad = 0; const ok = (n, g, i) => { if (!g) bad++; console.log((g ? 'ok   ' : 'FEHLER ') + n + (i ? ' · ' + i : '')); };
  const dist = await p.evaluate(() => { const r = window.__rm; r.prog.max = 37; r.chooseCls('ritter'); const out = [];
    for (const d of [0, 1, 2]) { r.opt.diff = d; let n = 0, g = 0, lv = 0, zero = 0;
      for (let i = 0; i < r.LEVELS.length; i++) { r.enterLevel(i); lv++; const k = r.enemies.filter(e => e.dread && !e.dead).length; n += k; if (!k) zero++; g += r.LV.allGroups.filter(G => G.list.length).length; }
      out.push({ d, n, g, lv, zero }); }
    return out; });
  for (const x of dist) console.log('Schwierigkeit ' + x.d + ': ' + x.n + ' Verheerer in ' + x.lv + ' Dungeons (' + x.g + ' Gruppen), ohne: ' + x.zero);
  ok('In jedem Dungeon gibt es Verheerer', dist.every(x => x.zero === 0));
  ok('Höhere Schwierigkeit bringt mehr Verheerer', dist[0].n < dist[1].n && dist[1].n < dist[2].n);
  /* Kampf: Held bleibt stehen, dann rollt er */
  const setup = async () => p.evaluate(() => { const r = window.__rm, H = r.H; r.opt.diff = 1; r.enterLevel(4);
    const e = r.enemies.find(e => e.dread && !e.mini && !e.elite) || r.enemies.find(e => e.dread); for (const o of r.enemies) if (o !== e && !o.dead && o.kind !== 'boss') { o.x += 9000; o.aggro = false; o.hx = o.x; o.hy = o.y; }
    document.getElementById('intro').hidden = true; const R = e.room; e.x = R.cx; e.y = R.cy; H.x = R.cx + 150; H.y = R.cy; H.hp = H.maxHp; H.inv = 0; H.dead = false; e.dmg = 0; e.aggro = true; e.st = 'chase'; e.dT = 99; e.stun = 0; window.__e = e; return { kind: e.kind, hp: e.maxHp }; });
  const info = await setup(); console.log('Verheerer: ' + JSON.stringify(info)); await p.waitForTimeout(700); await p.evaluate(() => { const e = window.__e, H = window.__rm.H; H.x = e.x + 150; H.y = e.y; H.hp = H.maxHp; e.st = 'chase'; e.dT = 0; });
  await p.waitForFunction(() => window.__e.st === 'dread', null, { timeout: 4000, polling: 16 });
  const tele = await p.evaluate(() => { const e = window.__e, H = window.__rm.H, tl = e.tele; if (tl.type === 'circle') { H.x = tl.cs[0].x + 10; H.y = tl.cs[0].y; } H.hp = H.maxHp; H.inv = 0; return { k: tl.k, T: tl.T, dread: tl.dread }; });
  await p.waitForTimeout(tele.T * 600); await p.screenshot({ path: __dirname + '/dread_tele.png' });
  await p.waitForFunction(() => window.__e.st !== 'dread', null, { timeout: 4000, polling: 16 }); await p.waitForTimeout(100);
  const loss = await p.evaluate(() => { const H = window.__rm.H; return 1 - H.hp / H.maxHp; });
  ok('Stehenbleiben im violetten Feld kostet viel Leben (Schwer)', loss > .25, tele.k + ': ' + Math.round(loss * 100) + ' %');
  await p.screenshot({ path: __dirname + '/dread_hit.png' });
  /* Ausweichen: Treffer des Helden brechen den Angriff nicht ab, Rolle kurz vor dem Einschlag schützt */
  await p.evaluate(() => { const e = window.__e, H = window.__rm.H; e.st = 'chase'; e.dT = 0; e.stun = 0; e.x = e.room.cx; e.y = e.room.cy; H.x = e.x + 150; H.y = e.y; H.hp = H.maxHp; H.inv = 0; H.critNext = false; });
  await p.waitForFunction(() => window.__e.st === 'dread', null, { timeout: 4000, polling: 16 });
  await p.evaluate(() => { const r = window.__rm, e = window.__e, H = r.H, tl = e.tele; if (tl.type === 'circle') { H.x = tl.cs[0].x + 10; H.y = tl.cs[0].y; } H.hp = H.maxHp; H.inv = 0; for (let k = 0; k < 5; k++) r.hitEnemy && r.hitEnemy(e, 1, false, 0, 0); });
  const still = await p.evaluate(() => window.__e.st === 'dread');
  ok('Treffer unterbrechen den violetten Angriff nicht', still);
  await p.waitForFunction(() => window.__e.st === 'dread' && window.__e.t < .3, null, { timeout: 4000, polling: 16 });
  await p.evaluate(() => { const r = window.__rm, H = r.H; H.dashCd = 0; r.inp.mx = 0; r.inp.my = 1; r.doDash(); });
  await p.waitForFunction(() => window.__e.st !== 'dread', null, { timeout: 4000, polling: 16 }); await p.waitForTimeout(150);
  const dodge = await p.evaluate(() => { const r = window.__rm, H = r.H; r.inp.mx = r.inp.my = 0; return { loss: 1 - H.hp / H.maxHp, crit: H.critNext }; });
  ok('Rolle im letzten Moment: kein Schaden und nächster Treffer kritisch', dodge.loss < .05 && dodge.crit, JSON.stringify(dodge));
  /* Bild für den Spieler: Verheerer mit Seelenregen in einem Raum mit anderen Gegnern */
  await p.evaluate(() => { const r = window.__rm, H = r.H; r.enterLevel(6); const e = r.enemies.find(e => e.dread && !e.mini) || r.enemies.find(e => e.dread); H.x = e.x + 170; H.y = e.y + 40; H.hp = H.maxHp; for (const o of e.g.list) { o.aggro = true; o.dmg = 0; } e.dT = 99; e.st = 'chase'; window.__e = e; });
  await p.waitForTimeout(700); await p.evaluate(() => { const e = window.__e, H = window.__rm.H; H.x = e.x + 170; H.y = e.y + 40; e.st = 'chase'; e.dT = 0; });
  await p.waitForFunction(() => window.__e.st === 'dread' && window.__e.t < window.__e.tele.T * .5, null, { timeout: 5000, polling: 16 }); await p.screenshot({ path: __dirname + '/dread_raum.png' });
  console.log('errors', errs.slice(0, 3), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
