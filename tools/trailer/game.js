// Gemeinsame Helfer für Szenen im aktuellen Spiel
const path = require('path');
const { open } = require('./lib');
const ROOT = path.resolve(__dirname, '../../prototype');
const CSS = 'body.nohud #hud{display:none!important} body.cine #wmCard,body.cine #wmTop,body.cine #wmZoom{display:none!important} body.cine #wmScroll{right:0!important} body.cine #wmMap{width:100%!important;margin:0!important} body.cine.hoch #wmMap{width:648px!important;margin:0 -54px!important} body.cine.hoch #wmPadT,body.cine.hoch #wmPadB{height:0!important}';
async function start(opts = {}) {
  const g = await open(ROOT, Object.assign({ css: CSS }, opts)), p = g.p;
  await p.waitForFunction(() => !document.getElementById('start').disabled);
  await p.evaluate(() => { try { localStorage.clear(); } catch (e) {} });
  await p.click('#start'); await p.waitForTimeout(400);
  // Bühne: Held ausrüsten, Dungeon betreten, in einen großen Raum stellen, dessen Gegner entfernen
  g.stage = (cls, level, o = {}) => p.evaluate(({ cls, level, o }) => {
    const r = window.__rm; r.prog.max = 37; r.chooseCls(cls); r.gainXp(1); while (r.H.lv < (o.lv || 22)) r.gainXp(4000);
    for (const s of ['waffe', 'ruestung', 'helm', 'ring']) { const it = r.makeItem(o.ilvl || 24, o.rar === undefined ? 4 : o.rar, 0, s); r.takeItem(it); r.equip(it); }
    r.opt.shake = true; r.enterLevel(level); const H = r.H; H.inv = 9999; H.hp = H.maxHp; H.bag.length = 0;
    document.body.classList.toggle('nohud', !o.hud); document.querySelectorAll('#stack .toast').forEach(e => e.remove());
    if (o.room !== 'keep') { const bs = r.enemies.find(e => e.kind === 'boss'), inR = (R, e) => e && e.x > R.x - 40 && e.x < R.x + R.w + 40 && e.y > R.y - 40 && e.y < R.y + R.h + 40; const rooms = r.LV.rooms.filter(R => !R.sp && R !== r.LV.rooms[0] && !inR(R, bs)); let R = rooms[0]; for (const q of rooms) if (q.w * q.h > R.w * R.h) R = q; if (typeof o.room === 'number') R = r.LV.rooms[o.room];
      for (let i = r.enemies.length - 1; i >= 0; i--) if (r.enemies[i].kind !== 'boss') r.enemies.splice(i, 1); for (const q of r.LV.rooms) q.seen = true;
      H.x = R.cx + (o.dx || 0); H.y = R.cy + (o.dy || 0); window.__R = R; }
    return { room: window.__R && [Math.round(window.__R.w), Math.round(window.__R.h)], lv: H.lv, power: H.power };
  }, { cls, level, o });
  // Gegner im Ring oder Fächer um den Helden
  g.wave = (kinds, n, o = {}) => p.evaluate(({ kinds, n, o }) => { const r = window.__rm, H = r.H, R = window.__R, out = [];
    for (let i = 0; i < n; i++) { const a = (o.a0 === undefined ? 0 : o.a0) + (o.arc === undefined ? Math.PI * 2 : o.arc) * (i / n - (o.arc === undefined ? 0 : .5)) + (Math.random() - .5) * .2, d = (o.d || 280) + Math.random() * (o.dd === undefined ? 90 : o.dd);
      let x = H.x + Math.cos(a) * d, y = H.y + Math.sin(a) * d * .8; if (R) { x = Math.max(R.x + 50, Math.min(R.x + R.w - 50, x)); y = Math.max(R.y + 60, Math.min(R.y + R.h - 40, y)); }
      const e = r.spawnEnemy(kinds[i % kinds.length], x, y, o.lv || 14, o.elite && i === 0); e.aggro = true; if (o.hp) e.hp = e.maxHp = o.hp; out.push(e); } return out.length; }, { kinds, n, o });
  g.skill = k => p.evaluate(k => { const r = window.__rm; r.H.cd = {}; r.H.hp = r.H.maxHp; r.useSkill(k); }, k);
  g.def = () => p.evaluate(() => { const r = window.__rm; r.H.defCd = 0; r.useDef(); });
  g.face = a => p.evaluate(a => { window.__rm.H.face = a; }, a);
  return g;
}
// Einblendung unten links: großer Name, kleine Unterzeile
const l3 = (b, i, a, tief) => '<div class="l3' + (tief ? ' tief' : '') + '" style="opacity:' + a.toFixed(3) + ';transform:translateX(' + ((1 - a) * -30).toFixed(1) + 'px)"><b>' + b + '</b><i>' + i + '</i></div>';
const fade = a => a > 0 ? '<div class="fade" style="opacity:' + a.toFixed(3) + '"></div>' : '';
const flash = a => a > 0 ? '<div class="flash" style="opacity:' + a.toFixed(3) + '"></div>' : '';
module.exports = { start, l3, fade, flash, ROOT };
