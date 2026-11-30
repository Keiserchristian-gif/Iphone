// Aufnahme-Werkzeug für den Trailer: lässt das Spiel mit einer künstlichen Uhr laufen und speichert jedes Bild einzeln.
// So entsteht ein ruckelfreies 30-Bilder-Video, egal wie schnell der Rechner zeichnet. Geräusche werden mitgeschrieben.
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const HOCH = process.env.TRAILER_FORMAT === 'hoch';   // Hochkant-Fassung 1080 x 1920 statt 1920 x 1080
const FPS = 30, W = HOCH ? 540 : 960, H = HOCH ? 960 : 540, DSF = 2;
const OUT = (process.env.TRAILER_OUT || path.resolve(__dirname, '../../../trailer_out')) + (HOCH ? '_hoch' : '');
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png', '.html': 'text/html', '.css': 'text/css' };
const OVCSS = `
#__ov{position:fixed;inset:0;z-index:99999;pointer-events:none;font-family:"Cinzel",Georgia,serif;color:#f6e3b4;overflow:hidden}
#__ov .bar{position:absolute;left:0;right:0;height:0;background:#000}
#__ov .t{position:absolute;left:0;right:0;text-align:center;font-weight:900;letter-spacing:.08em;text-shadow:0 3px 18px rgba(0,0,0,.95),0 0 3px rgba(0,0,0,.9)}
#__ov .l3{position:absolute;left:44px;bottom:54px;text-align:left}
#__ov .l3 b{display:block;font-size:44px;font-weight:900;letter-spacing:.08em;color:#ffd77a;text-shadow:0 3px 16px rgba(0,0,0,.95),0 0 3px #000}
#__ov .l3 i{display:block;font-style:normal;font-family:system-ui,sans-serif;font-weight:800;font-size:15px;letter-spacing:.22em;text-transform:uppercase;color:#fff;text-shadow:0 2px 8px #000,0 0 2px #000;margin-top:2px}
#__ov .fade{position:absolute;inset:0;background:#000;opacity:0}
#__ov.hoch .l3{left:0;right:0;bottom:auto;top:150px;text-align:center;padding:0 22px}
#__ov.hoch .l3.tief{top:590px}
#__ov.hoch .l3 b{font-size:36px;line-height:1.12}
#__ov.hoch .l3 i{font-size:12.5px;letter-spacing:.18em;margin-top:6px}
#__ov .flash{position:absolute;inset:0;background:#fff;opacity:0}
`;
function serve(root, opts = {}) {
  root = path.resolve(root);
  const wrap = () => { let s = fs.readFileSync(path.join(root, 'spieltest.html'), 'utf8');
    // Geräusche mitschreiben (Zeit der künstlichen Uhr), statt sie abzuspielen
    s = s.replace('function play(k, vol, rate) {', 'function play(k, vol, rate) { (window.__sfx = window.__sfx || []).push([performance.now(), k, vol || 1, rate || 1]); return true;');
    return '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Cinzel:wght@700;900&display=swap"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}' + OVCSS + (opts.css || '') + '</style></head><body>' + s + '<div id="__ov"></div></body></html>'.replace('<div id="__ov">', '<div id="__ov"' + (HOCH ? ' class="hoch"' : '') + '>'); };
  const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(root, u); if (!f.startsWith(root) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
  return new Promise(res => srv.listen(0, () => res(srv)));
}
// Öffnet eine Seite mit künstlicher Uhr. rec(name) liefert einen Rekorder mit frame() und run(sek, jeBild).
async function open(root, opts = {}) {
  const srv = await serve(root, opts), port = srv.address().port;
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] });
  const p = await b.newPage({ viewport: { width: opts.w || W, height: opts.h || H }, deviceScaleFactor: opts.dsf || DSF, hasTouch: true });
  const errs = []; p.on('pageerror', e => errs.push('PAGEERR ' + e.message));
  await p.clock.install();
  await p.goto('http://127.0.0.1:' + port + (opts.page || '/'));
  let paused = false;
  const pause = async () => { if (paused) return; const now = await p.evaluate(() => Date.now()); await p.clock.pauseAt(now + 3000); paused = true; };
  const rec = name => {
    const dir = path.join(OUT, name); fs.rmSync(dir, { recursive: true, force: true }); fs.mkdirSync(dir, { recursive: true });
    let n = 0, t0 = null;
    const R = {
      dir, get n() { return n; }, get t() { return n / FPS; },
      async frame() { await pause(); if (t0 === null) t0 = await p.evaluate(() => { window.__sfx = []; return performance.now(); }); await p.clock.runFor(1000 / FPS); await p.screenshot({ path: path.join(dir, String(n).padStart(5, '0') + '.jpg'), type: 'jpeg', quality: 93 }); n++; },
      // läuft sek Sekunden; fn(t, i) wird vor jedem Bild aufgerufen (t = Sekunden seit Beginn dieses Abschnitts)
      async run(sek, fn) { const k = Math.round(sek * FPS); for (let i = 0; i < k; i++) { if (fn) await fn(i / FPS, i); await R.frame(); } },
      async done() { const sfx = t0 === null ? [] : await p.evaluate(t0 => (window.__sfx || []).map(e => [+((e[0] - t0) / 1000).toFixed(3), e[1], +e[2].toFixed(2), +e[3].toFixed(2)]), t0); fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify({ frames: n, fps: FPS, sfx })); console.log(name, n, 'Bilder,', sfx.length, 'Geräusche', errs.length ? errs.slice(0, 3) : ''); }
    };
    return R;
  };
  // Vorlauf ohne Aufnahme (künstliche Uhr läuft weiter, es wird nichts gespeichert)
  const skip = async (sek, real) => { await pause(); for (let i = 0; i < Math.round(sek * 20); i++) { await p.clock.runFor(50); if (real) await p.waitForTimeout(real); } };
  const ov = html => p.evaluate(h => { document.getElementById('__ov').innerHTML = h; }, html);
  const close = async () => { await b.close(); srv.close(); };
  return { p, rec, skip, ov, close, errs, pause };
}
// Einblendungen: weiche Kurven
const clamp = (x, a, b) => Math.max(a, Math.min(b, x)), ease = x => { x = clamp(x, 0, 1); return x * x * (3 - 2 * x); };
const io = (t, d, a = .25, o = .3) => Math.min(ease(t / a), ease((d - t) / o));   // ein- und ausblenden über die Dauer d
module.exports = { open, FPS, W, H, OUT, HOCH, clamp, ease, io };
