// node tview.js <klasse> <form> [what] -> view_<klasse>_<form>.png : Nah (vorn, schräg, Seite, hinten) + Spielansicht
const D = require('./drv.js'), fs = require('fs'); const { execSync } = require('child_process');
const cls = process.argv[2], f = process.argv[3], C = JSON.parse(fs.readFileSync('/home/user/Iphone/tools/blender/classes.json', 'utf8'))[cls];
const S = JSON.parse(fs.readFileSync(`specs_${cls}.json`, 'utf8'))[f]; const an = process.env.AN || 'knight_idle.glb', t = +(process.env.T || 0);
(async () => { process.env.MODEL = C.model; const d = await D(); const out = [];
  for (const n in S) if (fs.existsSync('glb/' + S[n].glb)) await d.p.evaluate(([n, s]) => window.piece(n, s), [n, S[n]]);
  await d.p.evaluate(a => window.anim(a), an);
  const views = [Math.PI / 2, Math.PI / 4, 0, -Math.PI / 2];
  for (let i = 0; i < 4; i++) { await d.shot({ t, th: views[i], cell: 400, F: +(process.env.F || 2.1), el: +(process.env.EL || 15), ty: +(process.env.TY || 0.95), what: 'all' }, `v${i}.png`); out.push(`v${i}.png`); }
  for (let i = 0; i < 4; i++) { await d.shot({ t, th: i * Math.PI / 2 + .3, cell: 480, ppm: 150, what: 'all' }, `g${i}.png`); out.push(`g${i}.png`); }
  await d.close();
  execSync(`python3 -c "
from PIL import Image
ims=[Image.open(f) for f in '${out.join(' ')}'.split()]
o=Image.new('RGB',(1600,720),(70,66,60))
for i,im in enumerate(ims[:4]): o.paste(im,(i*400,0),im)
for i,im in enumerate(ims[4:]): b=im.crop((120,100,360,420)); o.paste(b,(i*240+200,400),b)
o.save('view_${cls}_${f}.png')"`); })();
