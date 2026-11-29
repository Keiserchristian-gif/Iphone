"""Baut aus dem Spiel (prototype/spieltest.html) die eigenständige Web-App:
prototype/index.html, manifest.webmanifest und sw.js. Die Bilder und Töne in prototype/assets werden direkt mitbenutzt.
Aufruf: python3 tools/build_web.py"""
import os, re, json, hashlib
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'prototype')
src = open(os.path.join(ROOT, 'spieltest.html'), encoding='utf8').read()
# Kopfzeilen des Artifacts gehören hier in den <head>
src = re.sub(r'^<title>.*?</title>\n', '', src, count=1, flags=re.M)
src = re.sub(r'^<meta name="claude:[^>]*>\n', '', src, count=1, flags=re.M)
font = re.search(r'^<link rel="stylesheet" href="https://fonts\.googleapis\.com[^>]*>\n', src, flags=re.M)
if font: src = src.replace(font.group(0), '', 1)

# Kennung des Stands: ändert sich, sobald sich irgendeine Datei ändert
h = hashlib.sha1(src.encode('utf8')); files = []
for d, _, fs in os.walk(os.path.join(ROOT, 'assets')):
    for f in sorted(fs):
        if f.endswith('.md'): continue
        p = os.path.join(d, f); st = os.stat(p); rel = os.path.relpath(p, ROOT).replace(os.sep, '/')
        files.append(rel); h.update(('%s:%d:%d' % (rel, st.st_size, int(st.st_mtime))).encode())
BUILD = h.hexdigest()[:10]

index = '''<!doctype html>
<html lang="de">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, maximum-scale=1, user-scalable=no, viewport-fit=cover">
<title>Runenmark</title>
<meta name="apple-mobile-web-app-capable" content="yes">
<meta name="mobile-web-app-capable" content="yes">
<meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">
<meta name="apple-mobile-web-app-title" content="Runenmark">
<meta name="theme-color" content="#0a0b10">
<meta name="robots" content="noindex, nofollow">
<link rel="manifest" href="manifest.webmanifest">
<link rel="apple-touch-icon" href="icon-180.png">
<link rel="icon" type="image/png" href="icon-192.png">
%s<style>
html, body { height: 100%%; margin: 0; background: #0a0b10; }
body { position: fixed; inset: 0; overflow: hidden; font: 14px system-ui; }
img { max-width: 100%%; }
[hidden] { display: none !important; }
/* als App ohne Browserleisten: Abstand zu Kamera-Aussparung und Home-Balken */
body #hud { padding-top: max(10px, env(safe-area-inset-top, 0px)); padding-bottom: max(10px, env(safe-area-inset-bottom, 0px)); }
body .sheet, body #inv, body .overlay { padding-top: max(16px, env(safe-area-inset-top, 0px)); padding-bottom: max(24px, env(safe-area-inset-bottom, 0px)); }
#a2hs { color: #c9c0ab; font-size: 13px; line-height: 1.45; margin: 0; }
</style>
</head>
<body>
%s
<script>
/* Hinweis zum Symbol auf dem Home-Bildschirm, solange das Spiel noch im Browser läuft */
(function () {
  var standalone = window.navigator.standalone === true || (window.matchMedia && window.matchMedia('(display-mode: standalone)').matches);
  if (!standalone) { var c = document.querySelector('#intro .card'); if (c) { var p = document.createElement('p'); p.id = 'a2hs'; p.textContent = 'Als App: unten auf „Teilen“ tippen, dann „Zum Home-Bildschirm“.'; c.appendChild(p); } }
  if ('serviceWorker' in navigator) navigator.serviceWorker.register('sw.js').then(function (r) { r.update(); return navigator.serviceWorker.ready; }).then(function (r) { setTimeout(function () { if (r.active) r.active.postMessage('precache'); }, 9000); }).catch(function () {});
})();
</script>
<!-- Stand %s -->
</body>
</html>
''' % (font.group(0) if font else '', src, BUILD)
open(os.path.join(ROOT, 'index.html'), 'w', encoding='utf8').write(index)

manifest = {
    'name': 'Runenmark', 'short_name': 'Runenmark', 'description': 'Action-Rollenspiel: Dungeons, Bosse und Beute.', 'lang': 'de',
    'start_url': './', 'scope': './', 'display': 'standalone', 'orientation': 'any', 'background_color': '#0a0b10', 'theme_color': '#0a0b10',
    'icons': [{'src': 'icon-192.png', 'sizes': '192x192', 'type': 'image/png'}, {'src': 'icon-512.png', 'sizes': '512x512', 'type': 'image/png'}, {'src': 'icon-512.png', 'sizes': '512x512', 'type': 'image/png', 'purpose': 'maskable'}]
}
json.dump(manifest, open(os.path.join(ROOT, 'manifest.webmanifest'), 'w', encoding='utf8'), ensure_ascii=False, indent=1)

sw = '''/* Speichert das Spiel auf dem Gerät: schneller Start und spielbar ohne Netz. Jeder neue Stand bekommt einen eigenen Speicher. */
const CACHE = 'runenmark-%s';
self.addEventListener('install', e => { self.skipWaiting(); e.waitUntil(caches.open(CACHE).then(c => c.addAll(['./', 'manifest.webmanifest', 'assets/layers.js']).catch(() => {}))); });
self.addEventListener('activate', e => { e.waitUntil(caches.keys().then(ks => Promise.all(ks.filter(k => k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim())); });
/* nach dem Start lädt das Spiel im Hintergrund alle übrigen Bilder und Töne, damit es auch ohne Netz vollständig läuft */
self.addEventListener('message', e => {
  if (e.data !== 'precache') return;
  e.waitUntil(caches.open(CACHE).then(c => fetch('precache.json').then(r => r.json()).then(async list => { for (const f of list) { if (!(await c.match(f))) { try { const r = await fetch(f); if (r.ok) await c.put(f, r); } catch (x) { return; } } } })).catch(() => {}));
});
self.addEventListener('fetch', e => {
  const u = new URL(e.request.url);
  if (e.request.method !== 'GET' || u.origin !== location.origin) return;
  if (e.request.mode === 'navigate') { e.respondWith(fetch(e.request).then(r => { const cp = r.clone(); caches.open(CACHE).then(c => c.put('./', cp)); return r; }).catch(() => caches.match('./'))); return; }
  e.respondWith(caches.open(CACHE).then(c => c.match(e.request).then(hit => hit || fetch(e.request).then(r => { if (r.ok) c.put(e.request, r.clone()); return r; }))));
});
''' % BUILD
json.dump(files, open(os.path.join(ROOT, 'precache.json'), 'w'))
open(os.path.join(ROOT, 'sw.js'), 'w', encoding='utf8').write(sw)
print('Stand', BUILD, '· index.html', len(index) // 1024, 'KB ·', len(files), 'Dateien in assets')
