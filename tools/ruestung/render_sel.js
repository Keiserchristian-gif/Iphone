// Auswahl-Bilder der Rüstungsteile: Ruhehaltung, 8 Richtungen, 4 Bilder, Zelle 960, 300 px/m -> <OUT>/<teil>/sel/r<z>_c<s>.png
// node render_sel.js <klasse>
const D = require('./drv.js'), fs = require('fs');
const CLS = process.argv[2];
const D8 = [...Array(8)].map((_, i) => i * Math.PI / 4), TIMES = [0, .2, .4, .6];
let specs, OUT;
if (CLS === 'ritter') { specs = JSON.parse(fs.readFileSync('specs_ritter_new.json', 'utf8')); OUT = 'sel_out'; }
else { process.env.MODEL = JSON.parse(fs.readFileSync('/home/user/Iphone/tools/blender/classes.json', 'utf8'))[CLS].model; specs = JSON.parse(fs.readFileSync(`specs_${CLS}.json`, 'utf8')); OUT = 'sel_out_' + CLS; }
(async () => { const d = await D(); const names = [];
  for (const f of ['s', 'p']) for (const n in specs[f]) { if (process.env.PIECES && !process.env.PIECES.split(',').includes(n)) continue; await d.p.evaluate(([n, s]) => window.piece(n, s), [n + '_' + f, specs[f][n]]); if (specs[f][n].side === 'C') names.push(n + '_' + f); else names.push(n + '_' + f + ':0', n + '_' + f + ':1'); }
  await d.p.evaluate(a => window.anim(a), 'knight_idle.glb'); let cnt = 0; const t0 = Date.now();
  for (let r = 0; r < 8; r++) for (let c = 0; c < TIMES.length; c++) for (const n of names) {
    const dir = `${OUT}/${n.replace(':', '_')}/sel`; fs.mkdirSync(dir, { recursive: true });
    await d.shot({ t: TIMES[c], th: D8[r], cell: 960, ppm: 300, what: n }, `${dir}/r${r}_c${c}.png`); cnt++; }
  fs.writeFileSync(`${OUT}/sel.json`, JSON.stringify({ cols: 4, rows: 8, cell: 960 }));
  console.log(CLS, 'sel', cnt, ((Date.now() - t0) / 1000).toFixed(0) + 's'); await d.close(); })();
