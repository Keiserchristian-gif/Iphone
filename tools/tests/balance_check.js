// Kampfstärke über alle Dungeons: der Einstieg bleibt gut spielbar, später wird es fordernd,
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
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, hasTouch: true }); p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  const res = await p.evaluate(cls => {
    const r = window.__rm, H = r.H, rows = []; r.opt.r3d = false; r.prog.max = 99; r.chooseCls(cls);
    const gear = (L, rr) => { for (const slot of r.SLOTS) { const it = r.makeItem(L, 0, 0, slot); it.r = rr; it.plus = 0; it.aff = []; if (slot === 'waffe') it.type = r.CLS[cls].w[0]; H.bag.push(it); r.equip(it); } H.bag.length = 0; };
    const mobs = () => r.enemies.filter(e => e.kind !== 'boss' && !e.elite && e.K.dmg > 0).map(e => e.dread ? Object.assign(Object.create(e), { maxHp: e.maxHp / 1.5 }) : e), avg = (a, f) => a.reduce((s, e) => s + f(e), 0) / a.length;
    let last = 0, n = 0;
    for (let i = 0; i < 60; i++) {
      r.opt.diff = 0; try { r.enterLevel(i); } catch (e) { break; } if (!r.LV || r.LV.i !== i) break; n++;
      const tp = H.lv - 1; H.tal.str = Math.ceil(tp / 2); H.tal.vit = Math.floor(tp / 2); H.tal.dex = 0; H.tal.luck = 0;
      gear(last ? last + 2 : 1, i < 2 ? 1 : i < 5 ? 2 : 3);   // Beute des vorigen Dungeons: Gegnerstufe + 1 bis + 3
      const w = H.eq.waffe, wf = r.itemStats(w).dmg / ((6 + 3 * w.ilvl) * [1, 1.25, 1.6, 2.1][w.r]);   // Dolche und Bögen treffen schwächer, aber öfter: auf Schwerthiebe umrechnen
      const hit = H.dmg * (1 + H.crit / 100) / wf, row = { i: i + 1, dlv: r.LV.def.lv, hlv: H.lv, d: [] };
      for (const d of [0, 1, 2]) { r.opt.diff = d; r.enterLevel(i); const es = mobs(); r.enterLevel(i, 2); const bo = r.enemies.find(e => e.kind === 'boss'); row.d.push({ hp: avg(es, e => e.maxHp), kill: avg(es, e => e.maxHp / e.K.hp) / hit, die: H.maxHp / avg(es, e => e.dmg / e.K.dmg), roh: avg(es, e => e.maxHp) / hit, boss: bo ? bo.maxHp / hit : 0 }); }
      r.opt.diff = 0; r.enterLevel(i); row.elv = Math.round(avg(mobs(), e => e.lv)); last = row.elv; rows.push(row);
      for (let fl = 0; fl < 3; fl++) { r.enterLevel(i, fl); for (const e of r.enemies) r.gainXp(r.xpFor(e)); } r.gainXp(Math.round(r.xpNeedOld(H.lv) * .15));   // alle drei Ebenen besiegt, Dungeon abgeschlossen
    }
    // stark ausgerüsteter Held (mythisch, je +5) im zehnten Dungeon: Albtraum muss trotzdem fordern
    r.opt.diff = 0; r.enterLevel(9); for (const slot of r.SLOTS) { const it = r.makeItem(r.ELV + 3, 0, 0, slot); it.r = 5; it.plus = 5; it.aff = []; if (slot === 'waffe') it.type = r.CLS[cls].w[0]; H.bag.push(it); r.equip(it); } H.bag.length = 0;
    const hitG = r.heroHit(), stark = [0, 2].map(d => { r.opt.diff = d; r.enterLevel(9); const es = mobs(); return { kill: avg(es, e => e.maxHp / e.K.hp) / hitG, die: H.maxHp / avg(es, e => e.dmg / e.K.dmg) }; });
    // Schwierigkeit mitten im Dungeon umstellen: lebende Gegner müssen sofort stärker werden
    r.opt.diff = 0; r.enterLevel(3); const e0 = r.enemies[0], hp0 = e0.maxHp, d0 = e0.dmg; let sofort = null;
    if (r.setDiff) { r.setDiff(2); sofort = [e0.maxHp / hp0, e0.dmg / d0]; r.setDiff(0); sofort.push(e0.maxHp / hp0); }
    // weit über der Dungeon-Stufe: Gegner im ersten Dungeon dürfen nicht unter der Heldenstufe bleiben
    r.opt.diff = 0; r.enterLevel(0); const lo = Math.min(...r.enemies.map(e => e.lv));
    return { rows, sofort, lo, hlv: H.lv, n, stark, chp: Math.min(1, r.CLS[cls].hp) };
  }, CLS);
  const f1 = x => x.toFixed(1).padStart(6);
  console.log('Klasse ' + CLS + ' · ' + res.n + ' Dungeons');
  console.log(' Nr  Dungeon  Held  Gegner |  Normal: Treffer je Gegner / bis Held fällt / Boss |  Schwer                |  Albtraum');
  for (const r of res.rows) console.log(String(r.i).padStart(3), String(r.dlv).padStart(7), String(r.hlv).padStart(6), String(r.elv).padStart(7), ' | ' + r.d.map(d => f1(d.kill) + f1(d.die) + String(Math.round(d.boss)).padStart(6)).join('  | '));
  const ok = (name, good, info) => { if (!good) bad++; console.log((good ? 'ok   ' : 'FEHLER ') + name + (info ? ' · ' + info : '')); };
  const N = res.rows.map(r => r.d[0]), mm = (a, f) => [Math.min(...a.map(f)), Math.max(...a.map(f))].map(x => x.toFixed(1)).join(' bis ');
  // Stand Dezember 2026: Gegnerstufe = Dungeon-Stufe, Leveln bewusst dreimal langsamer, Gegner härter.
  // Der Einstieg (erste fünf Dungeons) muss gut spielbar bleiben, später darf es zäh werden, aber nicht unspielbar.
  const E = N.slice(0, 5);
  ok('Einstieg (Dungeon 1–5, Normal): 4 bis 10 Treffer je Gegner', E.every(d => d.kill >= 4 && d.kill <= 10), mm(E, d => d.kill));
  ok('Einstieg (Dungeon 1–5, Normal): Held hält mindestens 5,5 Treffer aus (zerbrechliche Klassen entsprechend weniger)', E.every(d => d.die >= 5.5 * res.chp), mm(E, d => d.die));
  ok('Normal überall: höchstens 25 Treffer je Gegner, Held hält mindestens 2,5 Treffer aus', N.every(d => d.kill <= 25 && d.die >= 2.5 * res.chp), mm(N, d => d.kill) + ' / ' + mm(N, d => d.die));
  ok('Normal: Boss braucht 100 bis 320 Treffer', N.every(d => d.boss >= 100 && d.boss <= 320), mm(N, d => d.boss));
  ok('Schwer: Gegner halten mindestens 1,6-mal so viel aus, Held hält höchstens 65 % so lange', res.rows.every(r => r.d[1].kill / r.d[0].kill >= 1.6 && r.d[1].die <= r.d[0].die * .65), 'Leben ×' + mm(res.rows, r => r.d[1].kill / r.d[0].kill) + ' · Aushalten ×' + mm(res.rows, r => r.d[1].die / r.d[0].die));
  ok('Albtraum: Gegner halten mindestens 2,45-mal so viel aus, Held hält höchstens 45 % so lange', res.rows.every(r => r.d[2].kill / r.d[0].kill >= 2.45 && r.d[2].die <= r.d[0].die * .45), 'Leben ×' + mm(res.rows, r => r.d[2].kill / r.d[0].kill) + ' · Aushalten ×' + mm(res.rows, r => r.d[2].die / r.d[0].die));
  const lvl = res.rows.map(r => r.hlv - r.dlv);
  ok('Stufenanstieg: Held beim Betreten jedes Dungeons höchstens 3 Stufen über der Dungeon-Stufe', lvl.every(d => d <= 3), 'Abstand ' + Math.min(...lvl) + ' bis ' + Math.max(...lvl));
  console.log('Hinweis: Held nur mit Dungeon-Erfahrung liegt am Ende ' + -Math.min(...lvl) + ' Stufen unter der Dungeon-Stufe (Welt, Aufträge und Bosse geben zusätzlich Erfahrung)');
  const G = res.stark; console.log('Rote Ausrüstung +5 im zehnten Dungeon · Normal: ' + G[0].kill.toFixed(1) + ' Treffer je Gegner, Held hält ' + G[0].die.toFixed(1) + ' aus · Albtraum: ' + G[1].kill.toFixed(1) + ' / ' + G[1].die.toFixed(1));
  ok('Starke Ausrüstung: Albtraum braucht trotzdem mindestens 5,5 Treffer je Gegner', G[1].kill >= 5.5);
  ok('Starke Ausrüstung lohnt sich: auf Normal fallen Gegner schneller als beim Durchschnittshelden', G[0].kill < 3.5);
  ok('Schwierigkeit wirkt sofort auf lebende Gegner', !!res.sofort && res.sofort[0] >= 2 && res.sofort[1] > 1.5 && Math.abs(res.sofort[2] - 1) < .02, JSON.stringify(res.sofort));
  ok('Gegnerstufe nach Dungeon: auch ein Held Stufe ' + res.hlv + ' trifft im ersten Dungeon Gegner ab Stufe 1', res.lo >= 1, 'schwächster Gegner Stufe ' + res.lo);
  console.log('errors', errs.slice(0, 3), bad ? bad + ' FEHLER' : 'alles ok'); await b.close(); srv.close(); process.exit(bad || errs.length ? 1 : 0);
})();
