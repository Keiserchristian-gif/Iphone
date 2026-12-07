// node tboot.js -> boots.png : je Klasse/Form Stiefel in 4 Drehungen, Seitenansicht (Figur schaut nach rechts)
const D = require('./drv.js'), fs = require('fs'); const { execSync } = require('child_process');
const CL = JSON.parse(fs.readFileSync('/home/user/Iphone/tools/blender/classes.json', 'utf8'));
(async () => { const rows = [];
  for (const cls of ['jaeger', 'magier', 'schurke', 'daemon']) { process.env.MODEL = CL[cls].model; const d = await D(); const S = JSON.parse(fs.readFileSync(`specs_${cls}.json`, 'utf8'));
    for (const f of ['s', 'p']) { const row = [];
      for (let i = 0; i < 4; i++) { await d.p.evaluate(([n, s]) => window.piece(n, s), ['boot', Object.assign({}, S[f].boot, { ry: i * Math.PI / 2 })]); await d.p.evaluate(a => window.anim(a), 'knight_idle.glb');
        const fn = `bo_${cls}_${f}_${i}.png`; await d.shot({ t: 0, th: 0, cell: 300, F: 1.1, el: +(process.env.EL||70), ty: 0.3, what: 'all' }, fn); row.push(fn); }
      rows.push([cls + '_' + f, row]); }
    await d.close(); }
  fs.writeFileSync('bo.json', JSON.stringify(rows));
  execSync(`python3 -c "
import json; from PIL import Image, ImageDraw
rows=json.load(open('bo.json')); o=Image.new('RGB',(320*4+90,300*len(rows)),(70,66,60)); dr=ImageDraw.Draw(o)
for j,(n,r) in enumerate(rows):
  dr.text((4,j*300+140),n,fill=(255,255,0))
  for i,f in enumerate(r): im=Image.open(f); o.paste(im,(90+i*320,j*300),im); dr.text((90+i*320+4,j*300+4),str(i*90),fill=(255,255,0))
o.save('boots.png')"`); })();
