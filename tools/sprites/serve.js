// Kleiner statischer Server für das Offline-Rendern der Figuren
const http = require('http'), fs = require('fs'), path = require('path');
const root = __dirname;
const types = { '.html': 'text/html', '.js': 'text/javascript', '.glb': 'model/gltf-binary', '.png': 'image/png', '.json': 'application/json' };
module.exports = () => new Promise(res => {
  const srv = http.createServer((q, r) => {
    const p = path.normalize(path.join(root, decodeURIComponent(q.url.split('?')[0])));
    if (!p.startsWith(root)) { r.writeHead(403); return r.end(); }
    fs.readFile(p, (e, d) => { if (e) { r.writeHead(404); return r.end('nf'); } r.writeHead(200, { 'Content-Type': types[path.extname(p)] || 'application/octet-stream' }); r.end(d); });
  });
  srv.listen(0, '127.0.0.1', () => res(srv));
});
