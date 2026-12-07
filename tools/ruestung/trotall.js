// node trotall.js <klasse> -> rot_<klasse>.png : je Teil/Form eine Reihe mit 8 Drehungen (Vorderansicht; Stiefel: Seitenansicht)
const D = require('./drv.js'), fs = require('fs'); const { execSync } = require('child_process');
const cls = process.argv[2], C = JSON.parse(fs.readFileSync('/home/user/Iphone/tools/blender/classes.json', 'utf8'))[cls];
const S = JSON.parse(fs.readFileSync(`specs_${cls}.json`, 'utf8'));
const Z = { helm: [0.8, 1.6, Math.PI / 2], sh: [0.9, 1.3, Math.PI / 2], leg: [0.9, 0.45, Math.PI / 2], boot: [0.9, 0.3, 0] };
const only = (process.argv[3] || '').split(',').filter(Boolean);
(async () => { process.env.MODEL = C.model; const d = await D(); const rows = [];
  for (const f of ['s', 'p']) for (const n of ['helm', 'sh', 'leg', 'boot']) { if (only.length && !only.includes(n + '_' + f)) continue; const sp = S[f][n]; if (!fs.existsSync('glb/' + sp.glb)) continue; const row = [];
    for (let i = 0; i < 8; i++) { await d.p.evaluate(([n, s]) => window.piece(n, s), [n, Object.assign({}, sp, { ry: i * Math.PI / 4 })]); await d.p.evaluate(a => window.anim(a), 'knight_idle.glb');
      const fn = `ro_${rows.length}_${i}.png`; await d.shot({ t: 0, th: Z[n][2], cell: 240, F: Z[n][0], el: 12, ty: Z[n][1], what: n }, fn); row.push(fn); }
    await d.p.evaluate(n => { window.piece(n, { glb: 'none' }).catch(() => 0); }, n).catch(() => 0);
    rows.push([n + '_' + f, row]); await d.p.reload(); await d.p.waitForFunction(() => window.ready); await d.p.evaluate(m => window.init(m), C.model); }
  await d.close();
  fs.writeFileSync('ro.json', JSON.stringify(rows));
  execSync(`python3 -c "
import json; from PIL import Image, ImageDraw
rows=json.load(open('ro.json')); o=Image.new('RGB',(240*8+90,240*len(rows)),(70,66,60)); dr=ImageDraw.Draw(o)
for j,(n,r) in enumerate(rows):
  dr.text((4,j*240+110),n,fill=(255,255,0))
  for i,f in enumerate(r): im=Image.open(f); o.paste(im,(90+i*240,j*240),im); dr.text((90+i*240+4,j*240+4),str(i*45),fill=(255,255,0))
o.save('rot_${cls}.png')"`); })();
