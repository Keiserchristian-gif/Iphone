// Zählt Zeichenaufrufe, deren Ausschnitt über den Rand des Bildes ragt (Safari zeichnet solche gar nicht). node rand.js <html-datei>
const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');
const ROOT = path.resolve(__dirname, '../../prototype'), FILE = process.argv[2] || ROOT + '/spieltest.html';
const wrap = () => '<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{margin:0;font:14px system-ui}img{max-width:100%}[hidden]{display:none!important}</style></head><body>' + fs.readFileSync(FILE, 'utf8') + '</body></html>';
const MIME = { '.js': 'text/javascript', '.webp': 'image/webp', '.jpg': 'image/jpeg', '.mp3': 'audio/mpeg', '.png': 'image/png' };
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url.split('?')[0]); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(wrap()); } const f = path.join(ROOT, u); if (!f.startsWith(ROOT) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); } r.writeHead(200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); fs.createReadStream(f).pipe(r); });
(async () => {
  await new Promise(r => srv.listen(0, r)); const port = srv.address().port; const b = await chromium.launch(); const errs = [];
  const p = await b.newPage({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 2, hasTouch: true }); p.on('pageerror', e => errs.push(e.message));
  await p.addInitScript(() => { window.__aus = 0; window.__alle = 0; const o = CanvasRenderingContext2D.prototype.drawImage; CanvasRenderingContext2D.prototype.drawImage = function (img, sx, sy, sw, sh) { if (arguments.length === 9) { window.__alle++; const w = img.naturalWidth || img.width, h = img.naturalHeight || img.height; if (sx < -1e-6 || sy < -1e-6 || sx + sw > w + 1e-6 || sy + sh > h + 1e-6) window.__aus++; } return o.apply(this, arguments); }; });
  await p.goto('http://127.0.0.1:' + port + '/'); await p.waitForFunction(() => !document.getElementById('start').disabled); await p.click('#start'); await p.waitForTimeout(300);
  for (const g of [3, 1]) {
    await p.evaluate(g => { const r = window.__rm; r.opt.gfx = g; r.chooseCls('magier'); }, g); await p.waitForTimeout(300);
    await p.evaluate(() => { const r = window.__rm; r.prog.max = 9; r.enterLevel(3); r.H.inv = 9999; const R = r.LV.rooms[1]; r.H.x = R.cx; r.H.y = R.cy; for (let i = 0; i < 8; i++) r.spawnEnemy(['skel', 'ghoul', 'archer', 'runner'][i % 4], r.H.x + 120 + i * 20, r.H.y + (i - 4) * 30, 3).aggro = true; });
    await p.waitForTimeout(3500); await p.evaluate(() => { window.__aus = 0; window.__alle = 0; }); await p.keyboard.down('KeyD'); await p.keyboard.down('Space'); await p.waitForTimeout(4000); await p.keyboard.up('KeyD'); await p.keyboard.up('Space');
    const spiel = await p.evaluate(() => [window.__aus, window.__alle]);
    await p.evaluate(() => { window.__rm.openMenu('eq'); window.__aus = 0; window.__alle = 0; }); await p.waitForTimeout(9500);
    const puppe = await p.evaluate(() => [window.__aus, window.__alle]); await p.evaluate(() => window.__rm.closeInv());
    console.log('Grafikstufe', ['Schnell', 'Mittel', 'Scharf', 'Ultra'][g], '| im Spiel über den Rand:', spiel[0], 'von', spiel[1], '| im Ausrüstungs-Menü:', puppe[0], 'von', puppe[1]);
  }
  console.log('errors', errs); await b.close(); srv.close();
})();
