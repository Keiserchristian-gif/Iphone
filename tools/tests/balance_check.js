// Gegner müssen mit dem Helden mitwachsen: über alle Dungeons bleiben die Kämpfe ähnlich fordernd,
// Schwer und Albtraum sind deutlich härter, und die Schwierigkeit wirkt sofort.
// Spielt den Fortschritt eines Durchschnittshelden durch (alle Gegner besiegt, epische Ausrüstung ohne Aufwertung).
// Treffer sind auf einen gewöhnlichen Gegner und auf Schwerthiebe umgerechnet (Oger und Golems halten ein Vielfaches aus,
// Dolche und Bögen treffen schwächer, aber öfter).
// node balance_check.js [html-datei] [klasse]
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype'), FILE = process.argv[2] || ROOT + '/spieltest.html', CLS = process.argv[3] || 'ritter';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><style>body{margin:0}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(FILE, 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.glb': 'model/gltf-binary' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = []; let bad = 0;
  const p = await b.newPage({ viewport: { width: 560, height: 300 }, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  const res = await p.evaluate(cls => {
    const r = window.__rm, H = r.H, rows = []; r.opt.r3d = false; r.prog.max = 99; r.chooseCls(cls);
    const gear = (L, rr) => { for (const slot of ['waffe', 'ruestung', 'helm', 'ring']) { const it = r.makeItem(L, 0, 0, slot); it.r = rr; it.plus = 0; it.aff = []; if (slot === 'waffe') it.type = r.CLS[cls].w[0]; H.bag.push(it); r.equip(it); } H.bag.length = 0; };
    const xpOf = e => Math.round((6 + e.lv * 3.5 + .03 * e.lv * e.lv) * (e.elite ? 3 : 1) * (e.kind === 'boss' ? 15 : 1) * (e.minion ? .25 : 1) * (e.K.xp || 1));
    const mobs = () => r.enemies.filter(e => e.kind !== 'boss' && !e.elite && e.K.dmg > 0), avg = (a, f) => a.reduce((s, e) => s + f(e), 0) / a.length;
    let last = 0, n = 0;
    for (let i = 0; i < 60; i++) {
      r.opt.diff = 0; try { r.enterLevel(i); } catch (e) { break; } if (!r.LV || r.LV.i !== i) break; n++;
      const tp = H.lv - 1; H.tal.str = Math.ceil(tp / 2); H.tal.vit = Math.floor(tp / 2); H.tal.dex = 0; H.tal.luck = 0;
      gear(last ? last + 2 : 1, i < 2 ? 1 : i < 5 ? 2 : 3);   // Beute des vorigen Dungeons: Gegnerstufe + 1 bis + 3
      const w = H.eq.waffe, wf = r.itemStats(w).dmg / ((6 + 3 * w.ilvl) * [1, 1.25, 1.6, 2.1][w.r]);   // Dolche und Bögen treffen schwächer, aber öfter: auf Schwerthiebe umrechnen
      const hit = H.dmg * (1 + H.crit / 100) / wf, row = { i: i + 1, dlv: r.LV.def.lv, hlv: H.lv, d: [] };
      for (const d of [0, 1, 2]) { r.opt.diff = d; r.enterLevel(i); const es = mobs(), bo = r.enemies.find(e => e.kind === 'boss'); row.d.push({ hp: avg(es, e => e.maxHp), kill: avg(es, e => e.maxHp / e.K.hp) / hit, die: H.maxHp / avg(es, e => e.dmg / e.K.dmg), roh: avg(es, e => e.maxHp) / hit, boss: bo ? bo.maxHp / hit : 0 }); }
      r.opt.diff = 0; r.enterLevel(i); row.elv = Math.round(avg(mobs(), e => e.lv)); last = row.elv; rows.push(row);
      let xp = 0; for (const e of r.enemies) xp += xpOf(e); r.gainXp(xp); r.gainXp(Math.round((30 * Math.pow(H.lv, 1.6) + 20) * .4));
    }
    // Schwierigkeit mitten im Dungeon umstellen: lebende Gegner müssen sofort stärker werden
    r.opt.diff = 0; r.enterLevel(3); const e0 = r.enemies[0], hp0 = e0.maxHp, d0 = e0.dmg; let sofort = null;
    if (r.setDiff) { r.setDiff(2); sofort = [e0.maxHp / hp0, e0.dmg / d0]; r.setDiff(0); sofort.push(e0.maxHp / hp0); }
    // weit über der Dungeon-Stufe: Gegner im ersten Dungeon dürfen nicht unter der Heldenstufe bleiben
    r.opt.diff = 0; r.enterLevel(0); const lo = Math.min(...r.enemies.map(e => e.lv));
    return { rows, sofort, lo, hlv: H.lv, n };
  }, CLS);
  const f1 = x => x.toFixed(1).padStart(6);
  console.log('Klasse ' + CLS + ' · ' + res.n + ' Dungeons');
  console.log(' Nr  Dungeon  Held  Gegner |  Normal: Treffer je Gegner / bis Held fällt / Boss |  Schwer                |  Albtraum');
  for (const r of res.rows) console.log(String(r.i).padStart(3), String(r.dlv).padStart(7), String(r.hlv).padStart(6), String(r.elv).padStart(7), ' | ' + r.d.map(d => f1(d.kill) + f1(d.die) + String(Math.round(d.boss)).padStart(6)).join('  | '));
  const ok = (name, good, info) => { if (!good) bad++; console.log((good ? 'ok   ' : 'FEHLER ') + name + (info ? ' · ' + info : '')); };
  const N = res.rows.map(r => r.d[0]), mm = (a, f) => [Math.min(...a.map(f)), Math.max(...a.map(f))].map(x => x.toFixed(1)).join(' bis ');
  ok('Normal: 2,5 bis 7 Treffer je gewöhnlichem Gegner in jedem Dungeon', N.every(d => d.kill >= 2.5 && d.kill <= 7), mm(N, d => d.kill));   // Spanne: Dungeon-Eigenheiten (Horden, Schleime)
  ok('Normal: Held hält 8 bis 16 Treffer aus', N.every(d => d.die >= 8 && d.die <= 16), mm(N, d => d.die));
  ok('Normal: Boss braucht 60 bis 160 Treffer', N.every(d => d.boss >= 60 && d.boss <= 160), mm(N, d => d.boss));
  ok('Schwer: Gegner halten mindestens 1,4-mal so viel aus und treffen härter', res.rows.every(r => r.d[1].hp / r.d[0].hp >= 1.4 && r.d[1].die < r.d[0].die * .8));
  ok('Albtraum: Gegner halten mindestens doppelt so viel aus und treffen härter', res.rows.every(r => r.d[2].hp / r.d[0].hp >= 2 && r.d[2].die < r.d[0].die * .6));
  ok('Schwierigkeit wirkt sofort auf lebende Gegner', !!res.sofort && res.sofort[0] >= 2 && res.sofort[1] > 1.5 && Math.abs(res.sofort[2] - 1) < .02, JSON.stringify(res.sofort));
  ok('Gegner wachsen mit: Held Stufe ' + res.hlv + ' im ersten Dungeon', res.lo >= res.hlv - 2, 'schwächster Gegner Stufe ' + res.lo);
  console.log('errors', errs.slice(0, 3), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
