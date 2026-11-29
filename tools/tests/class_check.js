// Klassentest: jede Klasse wählen, hochstufen, alle Fähigkeiten an Gegnern auslösen
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 2, hasTouch: true });
  p.on('console', m => m.type() === 'error' && errs.push(m.text())); p.on('pageerror', e => errs.push('PAGEERR ' + e.message + '\n' + (e.stack || '').split('\n').slice(0, 4).join('\n')));
  await p.goto('http://127.0.0.1:' + port + '/');
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.click('#start'); await p.waitForTimeout(500);
  console.log('clsSel sichtbar', await p.evaluate(() => !document.getElementById('clsSel').hidden), 'Karten', await p.evaluate(() => document.querySelectorAll('#clslist button').length));
  await p.screenshot({ path: __dirname + '/c_select.png' });
  const only = process.argv[2];
  for (const c of ['ritter', 'jaeger', 'magier', 'schurke']) {
    if (only && only !== c) continue;
    await p.evaluate(c => { const r = window.__rm; r.chooseCls(c); r.gainXp(1); while (r.H.lv < 10) r.gainXp(400); r.enterLevel(0); }, c);
    await p.waitForTimeout(1500);
    const info = await p.evaluate(() => { const r = window.__rm, H = r.H; return { cls: H.cls, lv: H.lv, w: H.eq.waffe && H.eq.waffe.type + ':' + H.eq.waffe.name, hp: H.maxHp, dmg: Math.round(H.dmg), crit: H.crit, spd: Math.round(H.speed), btn: ['bAtk', 'bDash', 'bBlock', 'bWirbel', 'bSturm', 'bSpalt', 'bZorn'].map(id => getComputedStyle(document.getElementById(id)).getPropertyValue('--ic').replace(/.*i_|\.webp.*/g, '') + (document.getElementById(id).hidden ? '(aus)' : '')).join(' ') }; });
    console.log(JSON.stringify(info));
    const C = await p.evaluate(() => window.__rm.CLS[window.__rm.H.cls].un.filter(u => u.btn).map(u => u.k));
    const spawn = () => p.evaluate(() => { const r = window.__rm, H = r.H; if (window.__t) for (const e of window.__t) { const i = r.enemies.indexOf(e); if (i >= 0) r.enemies.splice(i, 1); } const out = []; for (let i = 0; i < 5; i++) { const a = H.face + (i - 2) * .35; const e = r.spawnEnemy('skel', H.x + Math.cos(a) * (90 + i * 12), H.y + Math.sin(a) * (90 + i * 12), 10); e.hp = e.maxHp = 5000; out.push(e); } window.__t = out; H.hp = H.maxHp; H.inv = 99; });
    for (const k of [...C, 'DEF', 'ATK', 'DASH']) {
      await spawn(); await p.waitForTimeout(150);
      const before = await p.evaluate(() => window.__t.reduce((s, e) => s + e.hp, 0));
      await p.evaluate(k => { const r = window.__rm, H = r.H; if (k === 'DEF') { H.cls === 'ritter' ? 0 : r.useDef(); } else if (k === 'ATK') { for (let i = 0; i < 1; i++) document.getElementById('bAtk').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, pointerId: 5 })); } else if (k === 'DASH') { document.getElementById('bDash').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, pointerId: 6 })); } else { H.cd = {}; r.useSkill(k); } }, k);
      await p.waitForTimeout(k === 'hagel' || k === 'blizzard' || k === 'meteor' || k === 'tanz' ? 600 : 450);
      await p.screenshot({ path: __dirname + '/c_' + c + '_' + k + '.png' });
      await p.waitForTimeout(k === 'hagel' || k === 'blizzard' || k === 'meteor' || k === 'falle' ? 3600 : 1300);
      await p.evaluate(() => { for (const id of ['bAtk', 'bDash']) document.getElementById(id).dispatchEvent(new PointerEvent('pointerup', { bubbles: true, pointerId: id === 'bAtk' ? 5 : 6 })); });
      const res = await p.evaluate(() => { const r = window.__rm; return { hp: window.__t.reduce((s, e) => s + e.hp, 0), stun: window.__t.filter(e => e.stun > 0).length, dot: window.__t.filter(e => e.dot).length, slow: window.__t.filter(e => e.slowT > 0).length, hide: +r.H.hideT.toFixed(1), defCd: +r.H.defCd.toFixed(1), fz: r.fzones.length }; });
      console.log(' ', k.padEnd(9), 'Schaden', Math.round(before - res.hp), 'betäubt', res.stun, 'dot', res.dot, 'langsam', res.slow, 'versteckt', res.hide, 'defCd', res.defCd);
    }
    await p.evaluate(() => { window.__rm.H.inv = 0; window.__rm.openMenu && 0; });
  }
  // Speichern und Laden: Klassen bleiben getrennt
  const sv = await p.evaluate(() => { const d = JSON.parse(localStorage.getItem('runenmark-spieltest-v1')); return { cls: d.cls, chars: Object.keys(d.chars).map(k => k + ':' + d.chars[k].lv) }; });
  console.log('save', JSON.stringify(sv));
  await p.reload(); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(600);
  console.log('nach Neuladen', await p.evaluate(() => ({ cls: window.__rm.H.cls, lv: window.__rm.H.lv, levels: !document.getElementById('levels').hidden, sel: !document.getElementById('clsSel').hidden })));
  await p.screenshot({ path: __dirname + '/c_levels.png' });
  await p.evaluate(() => { window.__rm.enterLevel(0); }); await p.waitForTimeout(600);
  await p.evaluate(() => window.__rm.openMenu('held')); await p.waitForTimeout(400); await p.screenshot({ path: __dirname + '/c_held.png' });
  console.log('errors', errs.slice(0, 8)); await b.close(); srv.close();
})();
