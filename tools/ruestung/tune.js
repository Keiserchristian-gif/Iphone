// node tune.js '<json specs>'  -> tune.png: Nahansichten von vorn, schräg, Seite, hinten + Spielansicht
const D = require('./drv.js'); const { execSync } = require('child_process');
const specs = JSON.parse(process.argv[2]); const an = process.argv[3] || 'knight_idle.glb', t = +(process.argv[4] || 0);
(async () => { const d = await D();
  for (const n in specs) console.log(n, JSON.stringify(await d.p.evaluate(([n, s]) => window.piece(n, s), [n, specs[n]])));
  await d.p.evaluate(a => window.anim(a), an);
  const views = [[Math.PI / 2, 15], [Math.PI / 4, 15], [0, 15], [-Math.PI / 2, 15]]; const fs = [];
  for (let i = 0; i < views.length; i++) { await d.shot({ t, th: views[i][0], cell: 400, F: +(process.env.ZF || 2.1), el: views[i][1], ty: +(process.env.ZY || 0.95), what: 'all' }, `tv${i}.png`); fs.push(`tv${i}.png`); }
  for (let i = 0; i < 4; i++) { await d.shot({ t, th: i * Math.PI / 2 + .3, cell: 480, ppm: 150, what: 'all' }, `tg${i}.png`); fs.push(`tg${i}.png`); }
  await d.close();
  execSync(`python3 -c "
from PIL import Image
ims=[Image.open(f) for f in '${fs.join(' ')}'.split()]
a=ims[:4]; b=[i.crop((120,100,360,420)) for i in ims[4:]]
o=Image.new('RGB',(1600,720),(70,66,60))
for i,im in enumerate(a): o.paste(im,(i*400,0),im)
for i,im in enumerate(b): o.paste(im,(i*240+200,400),im)
o.save('tune.png')"`);
})();
