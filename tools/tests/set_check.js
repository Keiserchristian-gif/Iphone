// Prüft Beine, Stiefel und Sets: Werte, Boni, Inventar-Anzeige, Umzug alter Spielstände
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = '/home/user/Iphone/prototype', OUT = process.argv[2] || __dirname;
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(ROOT + '/spieltest.html', 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
let bad = 0; const ok = (c, m) => { console.log((c ? 'ok   ' : 'FEHL ') + m); if (!c) bad++; };
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port;
  const b = await chromium.launch(); const errs = [];
  // alter Spielstand: Ritter Stufe 12 ohne Beine und Stiefel
  const ctx = await b.newContext({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, hasTouch: true });
  const p = await ctx.newPage(); p.on('console', m => { if (m.text().includes('LOADERR')) console.log(m.text()); }); p.on('pageerror', e => errs.push('PAGEERR ' + e.stack.split('\n').slice(0,3).join(' <- ')));
  await ctx.addInitScript(() => { if (sessionStorage.getItem('done')) return; sessionStorage.setItem('done', 1); (() => { const it = (id, slot, extra) => Object.assign({ id, slot, r: 2, ilvl: 11, plus: 0, aff: [], name: 'Alt' }, extra); localStorage.setItem('runenmark-spieltest-v1', JSON.stringify({ v: 1, cls: 'ritter', uid: 50, dv: 1, ov: 2, prog: { max: 5 }, opt: {}, chars: { ritter: { lv: 12, xp: 0, gold: 10, eq: { waffe: it(1, 'waffe', { type: 'sword' }), ruestung: it(2, 'ruestung'), helm: it(3, 'helm'), ring: it(4, 'ring') }, bag: [], kills: 0, tal: {}, tp: 0 } } })); })(); });
  await p.goto('http://127.0.0.1:' + port + '/');
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  const key = await p.evaluate(() => Object.keys(localStorage)); console.log('keys', key);
  await p.click('#start'); await p.waitForTimeout(400);
  const mig = await p.evaluate(() => { const H = window.__rm.H; return { lv: H.lv, b: H.eq.beine && H.eq.beine.name, s: H.eq.stiefel && H.eq.stiefel.name }; });
  ok(mig.lv === 12 && mig.b && mig.s, 'Alter Spielstand bekommt einfache Beine und Stiefel · ' + JSON.stringify(mig));
  const r1 = await p.evaluate(() => {
    const r = window.__rm, H = r.H; r.chooseCls('schurke'); while (H.lv < 20) r.gainXp(5000);
    const out = {}; const base = { hp: H.maxHp, crit: H.crit, back: H.sb.back };
    const pieces = []; for (let i = 0; i < 4; i++) { const it = r.makeSetItem(20); pieces.push(it.slot); H.bag.push(it); }
    out.uniq = new Set(pieces).size; out.names = pieces;
    for (const it of H.bag.slice()) if (it.set) r.equip(it);
    out.si = r.setInfo(); out.sb = H.sb; out.base = base; out.hp = H.maxHp;
    out.st = (H.eq[pieces[0]] || {}).st; out.junkKeepsSet = (() => { const x = r.makeSetItem(5); H.bag.push(x); return r.isUpgrade(x); })();
    return out;
  });
  ok(r1.uniq === 4, 'Vier Set-Teile füllen erst die fehlenden Plätze · ' + r1.names.join(','));
  ok(r1.si.n === 4 && r1.sb.back > 0.3 && r1.sb.backHeal > 0 && r1.sb.cdr < 1, 'Schurken-Set: 4 Teile, Boni aktiv · ' + JSON.stringify(r1.sb));
  await p.evaluate(() => { document.getElementById('levels').hidden = true; window.__rm.enterLevel(3); }); await p.waitForTimeout(1200);
  await p.evaluate(() => { window.__rm.closeInv(); window.__rm.openMenu('eq'); }); await p.waitForTimeout(400);
  await p.screenshot({ path: OUT + '/set_eq.png' });
  await p.evaluate(() => { const H = window.__rm.H, it = ['helm', 'ruestung', 'schulter', 'beine', 'stiefel'].map(k => H.eq[k]).find(i => i && i.set), s = document.querySelector('.dollrow .slot[data-id="' + it.id + '"]') || document.querySelector('.slot[data-id="' + it.id + '"]'); s.click(); }); await p.waitForTimeout(300);
  await p.evaluate(() => document.getElementById('detail').scrollIntoView({ block: 'start' })); await p.waitForTimeout(200);
  await p.screenshot({ path: OUT + '/set_detail.png' });
  // Boni der anderen Klassen
  const r2 = await p.evaluate(() => {
    const r = window.__rm, H = r.H, out = {};
    for (const c of ['ritter', 'jaeger', 'magier']) { r.closeInv(); r.chooseCls(c); while (H.lv < 40) r.gainXp(50000); const h0 = H.maxHp, c0 = H.crit; for (let i = 0; i < 4; i++) { const it = r.makeSetItem(40); H.bag.push(it); r.equip(it); } out[c] = { st: H.eq.helm && H.eq.helm.st, n: r.setInfo().n, sb: H.sb }; }
    return out;
  });
  ok(r2.ritter.n === 4 && r2.ritter.sb.rage > .3 && r2.ritter.sb.hp > .1, 'Ritter-Set Stufe III wirkt · ' + JSON.stringify(r2.ritter));
  ok(r2.jaeger.n === 4 && r2.jaeger.sb.psn > 1.5 && r2.jaeger.sb.psnHit > .3, 'Waldläufer-Set wirkt · ' + JSON.stringify(r2.jaeger.sb));
  ok(r2.magier.n === 4 && r2.magier.sb.crit >= 12 && r2.magier.sb.bar, 'Magier-Set wirkt · ' + JSON.stringify(r2.magier.sb));
  // Querformat
  await p.setViewportSize({ width: 844, height: 390 }); await p.evaluate(() => { const r = window.__rm; r.closeInv(); document.getElementById('levels').hidden = true; r.enterLevel(2); }); await p.waitForTimeout(800);
  await p.evaluate(() => { window.__rm.closeInv(); window.__rm.openMenu('eq'); }); await p.waitForTimeout(400); await p.screenshot({ path: OUT + '/set_eq_land.png' });
  ok(!errs.length, 'keine Fehler · ' + errs.join(' | '));
  await b.close(); srv.close(); console.log(bad ? bad + ' FEHLER' : 'alles ok'); process.exit(bad ? 1 : 0);
})();
