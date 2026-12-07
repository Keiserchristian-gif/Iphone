// Rendert alle Teile (je Form) für alle Bewegungen einer Klasse: <out>/<teil>_<form>/<bewegung>/r<z>_c<s>.png
// node render.js [klasse] [bewegungen]   klasse: ritter (Standard) | jaeger | magier | schurke | daemon
const D = require('./drv.js'), fs = require('fs');
const CLS = process.argv[2] || 'ritter', only0 = process.argv[3];
const RUN = 0.7333, D8 = [...Array(8)].map((_, i) => i * Math.PI / 4);
const lin = (a, b, n) => [...Array(n)].map((_, i) => +(a + (b - a) * i / (n - 1)).toFixed(4)), cyc = (d, n) => [...Array(n)].map((_, i) => +(d * i / n).toFixed(4));
let HERO, specs, OUT;
if (CLS === 'ritter') {
  HERO = { run: ['knight_run', 480, cyc(RUN, 12)], idle: ['knight_idle', 480, [0, .2, .4, .6, .4, .2]], atk: ['knight_atk', 480, lin(.5, .96, 12)], atk2: ['knight_atk2', 480, lin(.9, 1.5, 12)], slam: ['knight_slam', 480, lin(.95, 1.7, 12)], leap: ['knight_leap', 600, lin(1.62, 2.5, 7).concat([2.66])], spin: ['knight_spin', 480, [...Array(14)].map((_, i) => +(0.36 + i * 0.0664).toFixed(4))] };
  const EX = JSON.parse(fs.readFileSync('/home/user/Iphone/tools/blender/hero_extra.json', 'utf8')); for (const k in EX) HERO[k] = EX[k];
  specs = JSON.parse(fs.readFileSync('specs.json', 'utf8')); OUT = 'out';
} else {
  const C = JSON.parse(fs.readFileSync('/home/user/Iphone/tools/blender/classes.json', 'utf8'))[CLS]; process.env.MODEL = C.model; HERO = {};
  for (const a in C.anims) HERO[a] = [C.anims[a][0].replace(/\.glb$/, ''), a === 'leap' || a === 'die' ? 600 : 480, C.anims[a][1]];
  specs = JSON.parse(fs.readFileSync(`specs_${CLS}.json`, 'utf8')); OUT = 'out_' + CLS;
}
const ONE = { die: 2 };
const only = only0 ? only0.split(',') : Object.keys(HERO);
(async () => { const d = await D(); const S = specs; const names = [];
  for (const f of ['s', 'p']) for (const n in S[f]) { if (process.env.PIECES && !process.env.PIECES.split(',').includes(n)) continue; await d.p.evaluate(([n, s]) => window.piece(n, s), [n + '_' + f, S[f][n]]); if (S[f][n].side === 'C') names.push(n + '_' + f); else names.push(n + '_' + f + ':0', n + '_' + f + ':1'); }
  const t0 = Date.now(); let cnt = 0;
  for (const an of only) { const [glb, cell, times] = HERO[an]; await d.p.evaluate(a => window.anim(a), glb + '.glb');
    const dirs = an === 'spin' ? [Math.PI / 2] : D8;
    for (let r = 0; r < dirs.length; r++) { if (an in ONE && r !== ONE[an]) continue;
      for (let c = 0; c < times.length; c++) for (const n of names) {
        const dir = `${OUT}/${n.replace(':', '_')}/${an}`; fs.mkdirSync(dir, { recursive: true });
        await d.shot({ t: times[c], th: dirs[r], cell, ppm: 150, what: n }, `${dir}/r${an in ONE ? 0 : r}_c${c}.png`); cnt++; } }
    fs.writeFileSync(`${OUT}/${an}.json`, JSON.stringify({ cols: times.length, rows: an in ONE ? 1 : dirs.length, cell }));
    console.log(CLS, an, cnt, ((Date.now() - t0) / 1000).toFixed(0) + 's'); }
  await d.close(); })();
