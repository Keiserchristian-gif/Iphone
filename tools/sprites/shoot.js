// Aufruf: node shoot.js <job.json>
// job.json: { "info": ["a.glb"], "sets": [ { "out": "x.png", "url": "/glb/a.glb", "cell": 176, "times": [...], "dirs": [...], "weapon": true, "rot": [..], "pos": [..] } ] }
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');
const serve = require('./serve.js');
(async () => {
  const job = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
  const srv = await serve(), port = srv.address().port;
  const b = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const p = await b.newPage();
  p.on('console', m => { if (m.type() === 'error') console.log('ERR', m.text()); });
  p.on('pageerror', e => console.log('PAGEERR', e.message));
  await p.goto('http://127.0.0.1:' + port + '/render.html');
  await p.waitForFunction(() => window.ready, null, { timeout: 30000 });
  for (const u of job.info || []) console.log('INFO', u, JSON.stringify(await p.evaluate(u => window.info(u), u)));
  for (const s of job.sets || []) {
    const r = await p.evaluate(s => window.renderSet(s), s);
    fs.writeFileSync(path.join(__dirname, 'out', s.out), Buffer.from(r.png.split(',')[1], 'base64'));
    if (r.track && r.track.length) fs.writeFileSync(path.join(__dirname, 'out', s.out.replace('.png', '.track.json')), JSON.stringify(r.track));
    console.log('SET', s.out, 'faceOffset', r.off.toFixed(2), 'anchor', r.anchor.map(v => Math.round(v)), 'frames', s.times.length, 'dirs', s.dirs.length);
  }
  await b.close(); srv.close();
})().catch(e => { console.error(e); process.exit(1); });
