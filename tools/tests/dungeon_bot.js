const { chromium } = require('playwright');
const fs = require('fs');
const src = fs.readFileSync('/home/user/Iphone/prototype/spieltest.html', 'utf8');
const html = '<!doctype html><html><head><meta charset="utf-8"><base href="file:///home/user/Iphone/prototype/"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + src + '</body></html>';
fs.writeFileSync(__dirname + '/t.html', html);
const mode = process.argv[2] || 'look';
(async () => {
  const b = await chromium.launch();
  const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('console', m => m.type() === 'error' && errs.push(m.text()));
  p.on('pageerror', e => errs.push('PAGEERR ' + e.message + '\n' + e.stack));
  await p.goto('file://' + __dirname + '/t.html');
  const shot = n => p.screenshot({ path: __dirname + '/' + n + '.png' });
  const st = () => p.evaluate(() => { const r = window.__rm, L = r.LV; return { dng: L.i + 1, next: L.next, cp: L.cp, killed: L.killed, total: L.total, done: L.done, t: Math.round(L.t), hero: r.H.lv, hp: Math.round(r.H.hp), max: r.H.maxHp, power: r.H.power, prog: r.prog.max, deaths: window.__deaths, pos: [Math.round(r.H.x), Math.round(r.H.y)], foes: r.enemies.length }; });
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(500); await shot('v8_levels');
  if (mode === 'look') {
    // jeden Themen-Dungeon kurz ansehen: Eingang, erster Raum, Bossraum
    for (const i of [0, 1, 2, 4, 5]) {
      await p.evaluate(i => { const r = window.__rm; r.prog.max = 8; r.enterLevel(i); }, i);
      await p.waitForTimeout(900); await shot('v8_d' + i + '_a');
      await p.evaluate(() => { const r = window.__rm, q = r.LV.pts[1]; r.H.x = q.x; r.H.y = q.y + 150; });
      await p.waitForTimeout(1200); await shot('v8_d' + i + '_b');
      await p.evaluate(() => { const r = window.__rm, q = r.LV.end; r.H.x = q.x; r.H.y = q.y + 230; });
      await p.waitForTimeout(1200); await shot('v8_d' + i + '_c');
      const info = await p.evaluate(() => { const L = window.__rm.LV; return { rooms: L.rooms.map(R => R.type + '@' + R.gx + ',' + R.gy + ' ' + R.w + 'x' + R.h), foes: L.total, props: L.props.length, torches: L.torches.length, walls: [L.walls.top.length, L.walls.bot.length, L.walls.left.length, L.walls.right.length] }; });
      console.log('dungeon', i + 1, JSON.stringify(info));
    }
    // Menü
    await p.click('#pause'); await p.waitForTimeout(400); await shot('v8_menu_dng');
    await p.click('[data-k="opt"]'); await p.waitForTimeout(300); await shot('v8_menu_opt');
    await p.click('[data-a="tog"][data-k="fps"]'); await p.click('[data-a="tog"][data-k="left"]'); await p.click('[data-a="set"][data-k="gfx"][data-v="0"]'); await p.waitForTimeout(200); await shot('v8_menu_opt2');
    await p.click('[data-k="eq"]'); await p.waitForTimeout(300); await shot('v8_menu_eq');
    await p.click('[data-k="held"]'); await p.waitForTimeout(300); await shot('v8_menu_held');
    console.log('paused in menu', await p.evaluate(() => { const t0 = window.__rm.LV.t; return new Promise(r => setTimeout(() => r(window.__rm.LV.t === t0), 600)); }));
    await p.click('[data-a="close"]'); await p.waitForTimeout(700); await shot('v8_left');
    console.log('opt', JSON.stringify(await p.evaluate(() => window.__rm.opt)), 'saved', await p.evaluate(() => JSON.parse(localStorage.getItem('runenmark-spieltest-v1')).opt.left));
  } else {
    await p.click('.lvc'); await p.waitForTimeout(900); await shot('v8_start');
    await p.evaluate(() => {
      window.__deaths = 0;
      setInterval(() => {
        const r = window.__rm, H = r.H, L = r.LV; if (!document.getElementById('levels').hidden || !document.getElementById('result').hidden || !document.getElementById('inv').hidden) return;
        if (H.dead) { window.__deaths++; document.getElementById('respawn').click(); return; }
        const set = (c, v) => window.dispatchEvent(new KeyboardEvent(v ? 'keydown' : 'keyup', { code: c }));
        let t = null, bd = 300;
        for (const e of r.enemies) { const d = Math.hypot(e.x - H.x, e.y - H.y); if (d < bd && e.aggro) { bd = d; t = e; } }
        if (!t) for (const l of r.loot) { const d = Math.hypot(l.x - H.x, l.y - H.y); if (d < 260) { t = l; bd = d; break; } }
        if (!t && !L.done) { t = r.aim(); bd = Math.hypot(t.x - H.x, t.y - H.y); if (t.d < 200) { let b2 = 1e9; for (const e of r.enemies) { const d = Math.hypot(e.x - H.x, e.y - H.y); if (d < b2) { b2 = d; t = e; bd = d; } } } }
        ['KeyW', 'KeyA', 'KeyS', 'KeyD'].forEach(c => set(c, false));
        if (t && bd > 55) { const dx = t.x - H.x, dy = t.y - H.y; if (dx > 15) set('KeyD', 1); if (dx < -15) set('KeyA', 1); if (dy > 15) set('KeyS', 1); if (dy < -15) set('KeyW', 1); }
        if (H.hp < H.maxHp * .45) { set('KeyG', 1); set('KeyG', 0); }
        // Warnzeichen ausweichen: Kreise und Kegel von Gegnern, die gerade ausholen, und Einschläge
        let danger = null;
        for (const e of r.enemies) { const tl = e.tele; if (!tl || e.st !== 'wind' || e.t > .45) continue; const cx = tl.type === 'circle' && !tl.self ? tl.x : e.x, cy = tl.type === 'circle' && !tl.self ? tl.y : e.y, rr = tl.type === 'circle' ? tl.r : tl.type === 'cone' ? tl.r : tl.type === 'line' ? 0 : 0; if (rr && Math.hypot(H.x - cx, H.y - cy) < rr + 20) danger = { x: cx, y: cy }; }
        for (const z of r.zones) if (z.t < .5 && Math.hypot(H.x - z.x, H.y - z.y) < z.r + 20) danger = z;
        if (danger) { ['KeyW', 'KeyA', 'KeyS', 'KeyD'].forEach(c => set(c, false)); const dx = H.x - danger.x, dy = H.y - danger.y; if (dx > 0) set('KeyD', 1); else set('KeyA', 1); if (dy > 0) set('KeyS', 1); else set('KeyW', 1); set('ShiftLeft', 1); set('ShiftLeft', 0); }
        set('Space', 1);
        if (Math.random() < .08) { const c = ['KeyE', 'KeyQ', 'KeyR', 'KeyF'][Math.random() * 4 | 0]; set(c, 1); set(c, 0); }
        const tb = document.querySelector('.toast button'); if (tb) tb.click();
      }, 100);
    });
    const play = async (tag, max) => { for (let i = 0; i < max; i++) { await p.waitForTimeout(10000); const s = await st(); if (i === 1) await shot(tag + '_fight'); if (s.done) { console.log(tag, 'done', JSON.stringify(s)); return true; } if (i % 3 === 2) console.log(tag, (10 + i * 10) + 's', JSON.stringify(s)); } return false; };
    if (await play('v8_d1', 15)) {
      await p.waitForTimeout(7000); await shot('v8_result');
      console.log('result shown', await p.evaluate(() => !document.getElementById('result').hidden), await p.evaluate(() => document.getElementById('resT').innerText.replace(/\n/g, ' | ')));
      await p.click('#resNext'); await p.waitForTimeout(1500);
      if (await play('v8_d2', 18)) { await p.waitForTimeout(7000); await shot('v8_result2'); }
    }
    await shot('v8_end'); console.log('end', JSON.stringify(await st()));
  }
  console.log('errors', errs.slice(0, 8));
  await b.close();
})();
