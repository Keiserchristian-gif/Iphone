// Bildfolgen der Clips vorbereiten (JPEG je Bild, auf Zuschnitt und Ausgabegroesse gebracht).
// node prep_clips.js <usage.json> <shotsRoot> <shots916Root|-> <outdir> <ffmpeg>
const fs = require('fs'); const path = require('path'); const cp = require('child_process');
const [uj, root, root916, outdir, ff] = process.argv.slice(2);
const {use, src} = JSON.parse(fs.readFileSync(uj, 'utf8'));
const dims = f => { const r = cp.spawnSync(ff, ['-hide_banner', '-i', f], {encoding: 'utf8'}).stderr; const m = r.match(/Video:.*?, (\d{3,5})x(\d{3,5})/); return [+m[1], +m[2]]; };
let n = 0;
for (const [name, u] of Object.entries(use)) {
  const rel = src[u.src].f; let file = path.join(root, rel), native = false;
  if (u.p916 && root916 !== '-') { const f9 = path.join(root916, rel); if (fs.existsSync(f9) && fs.existsSync(path.join(path.dirname(f9), 'READY'))) { file = f9; native = true; } }
  if (!fs.existsSync(file)) { console.log('FEHLT', file); process.exitCode = 1; continue; }
  const [sw, sh] = dims(file);
  let ch = sh / u.zoom, cw = ch * u.ow / u.oh; if (cw > sw) { cw = sw; ch = cw * u.oh / u.ow; }
  let x = Math.min(Math.max(u.cx * sw - cw / 2, 0), sw - cw), y = Math.min(Math.max(u.cy * sh - ch / 2, 0), sh - ch);
  cw = Math.floor(cw / 2) * 2; ch = Math.floor(ch / 2) * 2; x = Math.floor(x); y = Math.floor(y);
  const dir = path.join(outdir, name); const sig = JSON.stringify([file, fs.statSync(file).mtimeMs, cw, ch, x, y, u.ow, u.oh, native]);
  const sf = path.join(dir, 'sig.json');
  if (fs.existsSync(sf) && fs.readFileSync(sf, 'utf8') === sig) { console.log('ok', name); continue; }
  fs.rmSync(dir, {recursive: true, force: true}); fs.mkdirSync(dir, {recursive: true});
  const r = cp.spawnSync(ff, ['-hide_banner', '-loglevel', 'error', '-y', '-i', file, '-vf', `crop=${cw}:${ch}:${x}:${y},scale=${u.ow}:${u.oh}:flags=lanczos`, '-q:v', '2', '-start_number', '1', path.join(dir, 'f%04d.jpg')], {encoding: 'utf8'});
  if (r.status) { console.log('FEHLER', name, r.stderr); process.exitCode = 1; continue; }
  let cnt = fs.readdirSync(dir).filter(f => f.endsWith('.jpg')).length; const need = Math.round(src[u.src].d * 30);
  for (; cnt < need; cnt++) fs.copyFileSync(path.join(dir, 'f' + String(cnt).padStart(4, '0') + '.jpg'), path.join(dir, 'f' + String(cnt + 1).padStart(4, '0') + '.jpg'));
  fs.writeFileSync(sf, sig); n++;
  console.log('Bildfolge', name, u.src, native ? '(Hochformat nativ)' : '', `${sw}x${sh} -> crop ${cw}x${ch}@${x},${y} -> ${u.ow}x${u.oh}`, need, 'Bilder');
}
