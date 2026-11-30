// Weltkarte: Kamerafahrt über alle 38 Dungeons
const { start, flash } = require('./game');
const { io, ease } = require('./lib');
(async () => {
  const g = await start(), p = g.p;
  await p.evaluate(() => { const r = window.__rm; r.prog.max = 17; r.chooseCls('ritter'); document.body.classList.add('cine'); });
  await p.waitForTimeout(1500);
  await p.evaluate(() => { document.querySelector('.wn[data-i="17"]').click(); });
  await p.waitForTimeout(1500);
  const max = await p.evaluate(() => { const s = document.getElementById('wmScroll'); return s.scrollHeight - s.clientHeight; });
  const R = g.rec('welt'), DUR = 3.2;
  await R.run(DUR, async t => { await p.evaluate(y => { const s = document.getElementById('wmScroll'); s.scrollTo({ top: y, left: 0, behavior: 'instant' }); }, max * (1 - ease(t / DUR) * .93));
    const a = io(t, DUR, .3, .3); await g.ov('<div class="t" style="top:36%;font-size:62px;color:#ffd77a;opacity:' + a.toFixed(3) + ';transform:scale(' + (1 + t * .02).toFixed(3) + ')">38 Dungeons</div><div class="t" style="top:52%;font-family:system-ui,sans-serif;font-size:19px;letter-spacing:.3em;color:#fff;opacity:' + a.toFixed(3) + '">FÜNF REICHE · EINE WELT</div>' + flash(Math.max(0, .5 - t * 4))); });
  await R.done(); await g.close();
})();
