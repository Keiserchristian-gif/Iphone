const { chromium } = require('playwright'); const fs = require('fs'); const serve = require('./serve.js');
module.exports = async () => {
  const srv = await serve(), port = srv.address().port;
  const b = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const p = await b.newPage(); p.on('console', m => { if (m.type() === 'error') console.log('C', m.text()); }); p.on('pageerror', e => console.log('PE', e.message));
  await p.goto('http://127.0.0.1:' + port + '/lay.html'); await p.waitForFunction(() => window.ready, null, { timeout: 30000 });
  await p.evaluate(m => window.init(m), process.env.MODEL || '');
  const shot = async (o, f) => { const d = await p.evaluate(o => window.frame(o), o); fs.writeFileSync(f, Buffer.from(d.split(',')[1], 'base64')); };
  return { p, b, srv, shot, close: async () => { await b.close(); srv.close(); } };
};
