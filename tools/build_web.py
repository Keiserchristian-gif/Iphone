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

# Kennung je Datei (aus dem Inhalt): hängt als ?v=… an jeder Adresse, die das Spiel lädt
ver = {}
for f in files: ver[f] = hashlib.sha1(open(os.path.join(ROOT, f), 'rb').read()).hexdigest()[:10]
# die Datenliste der Figuren gehört fest zum Spielstand: sie steht direkt in der Seite statt in einer eigenen Datei
lay = open(os.path.join(ROOT, 'assets', 'layers.js'), encoding='utf8').read()
tag = '<script src="assets/layers.js"></script>'
assert src.count(tag) == 1
src = src.replace(tag, '<script>window.BUILD = "' + BUILD + '"; window.AV = ' + json.dumps({k: v for k, v in ver.items() if k != 'assets/layers.js'}, separators=(',', ':')) + ';\n' + lay.strip() + '</script>')
# ebenso die Spur der linken Hand (zweite Waffe des Kriegers)
tag2 = '<script src="assets/trkl.js"></script>'
if tag2 in src: src = src.replace(tag2, '<script>' + open(os.path.join(ROOT, 'assets', 'trkl.js'), encoding='utf8').read().strip() + '</script>')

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
body .sheet, body .overlay { padding-top: max(16px, env(safe-area-inset-top, 0px)); padding-bottom: max(24px, env(safe-area-inset-bottom, 0px)); }
#a2hs { color: #c9c0ab; font-size: 13px; line-height: 1.45; margin: 0; }
</style>
<script>
/* iPhone als App vom Home-Bildschirm: manche iOS-Versionen melden die Fensterhöhe um die Statusleiste zu klein, dann bleibt unten ein schwarzer Streifen. Fehlt nur so ein Stück, wird die Seite auf die volle Bildschirmhöhe gezogen. */
(function () {
  if (!navigator.standalone) return;
  function fix() {
    var d = document.body; if (!d) return;
    var port = innerHeight > innerWidth, full = port ? Math.max(screen.width, screen.height) : Math.min(screen.width, screen.height), gap = full - innerHeight, h = gap > 0 && gap <= 90 ? full + 'px' : '';
    if (d.style.height !== h) { d.style.height = h; d.style.bottom = h ? 'auto' : ''; setTimeout(function () { dispatchEvent(new Event('resize')); }, 0); }
  }
  addEventListener('resize', function () { fix(); setTimeout(fix, 350); });
  addEventListener('DOMContentLoaded', fix); addEventListener('load', fix);
})();
</script>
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

sw = '''/* Speichert das Spiel auf dem Gerät: schneller Start und spielbar ohne Netz.
   Die Seite kommt immer frisch aus dem Netz (ohne Netz aus dem Speicher). Bilder und Töne tragen die Kennung
   ihres Inhalts in der Adresse (?v=…): eine gespeicherte Datei kann deshalb nie zu einem anderen Stand gehören.
   Ein neuer Service Worker übernimmt erst beim nächsten Start der App, nie mitten im Laden. */
const CACHE = 'runenmark-%s', ASSETS = 'runenmark-assets';
/* räumt auf: behält nur Dateien des aktuellen Stands; passende Dateien ohne Kennung werden übernommen statt neu geladen */
async function sync() {
  const c = await caches.open(ASSETS), now = await fetch('precache.json', { cache: 'no-store' }).then(r => r.json());
  const old = await c.match('versions.json').then(r => r ? r.json() : {}).catch(() => ({})), base = new URL('./', self.registration.scope).href, plain = new Set(now.plain);
  for (const q of await c.keys()) {
    const u = new URL(q.url); if (!u.href.startsWith(base)) continue; const f = u.pathname.slice(new URL(base).pathname.length), v = u.searchParams.get('v'), cur = now.v[f];
    if (f === 'versions.json') continue;
    if (v) { if (v !== cur) await c.delete(q); continue; }
    if (cur && old[f] === cur) { if (plain.has(f)) continue; const key = f + '?v=' + cur; if (!(await c.match(key))) { const r = await c.match(q); if (r) await c.put(key, r); } }
    await c.delete(q);
  }
  await c.put('versions.json', new Response(JSON.stringify(now.v), { headers: { 'content-type': 'application/json' } }));
  return { c, now };
}
let first = false;   // erste Installation: dann darf der Worker die offene Seite sofort übernehmen, es gibt keinen Vorgänger
self.addEventListener('install', e => { first = !self.registration.active; e.waitUntil(caches.open(CACHE).then(c => c.addAll(['./', 'manifest.webmanifest']).catch(() => {}))); });
self.addEventListener('activate', e => { e.waitUntil(caches.keys().then(ks => Promise.all(ks.filter(k => k !== CACHE && k !== ASSETS).map(k => caches.delete(k)))).then(() => sync().catch(() => {})).then(() => first ? self.clients.claim() : 0)); });
/* nach dem Start lädt das Spiel im Hintergrund die übrigen Bilder und Töne, damit es auch ohne Netz läuft */
self.addEventListener('message', e => {
  if (e.data !== 'precache') return;
  e.waitUntil(sync().then(async ({ c, now }) => { for (const f of now.pre) { if (!(await c.match(f))) { try { const r = await fetch(f); if (r.ok) await c.put(f, r); } catch (x) { return; } } } }).catch(() => {}));
});
self.addEventListener('fetch', e => {
  const u = new URL(e.request.url);
  if (e.request.method !== 'GET' || u.origin !== location.origin) return;
  if (e.request.mode === 'navigate') { e.respondWith(fetch(e.request).then(r => { const cp = r.clone(); caches.open(CACHE).then(c => c.put('./', cp)); return r; }).catch(() => caches.match('./'))); return; }
  if (u.pathname.endsWith('/precache.json') || u.pathname.endsWith('/sw.js')) return;
  const asset = u.pathname.indexOf('/assets/') >= 0;
  e.respondWith(caches.open(asset ? ASSETS : CACHE).then(c => c.match(e.request).then(hit => hit || fetch(e.request).then(r => { if (r.ok) c.put(e.request, r.clone()); return r; }).catch(x => c.match(e.request, { ignoreSearch: true }).then(alt => { if (alt) return alt; throw x; })))));
});
''' % BUILD
# ohne Kennung fragt die Seite nur die Symbole und das Titelbild an (aus CSS und HTML heraus)
plain = [f for f in files if re.match(r'assets/(i_[^/]*\.webp|keyart\.jpg|lib/.*)$', f)]   # werden ohne Kennung angefragt (Symbole im Menü, 3D-Bibliothek)
# Figuren der drei weiteren Klassen werden erst geladen und gespeichert, wenn man sie spielt
pre = [f + '?v=' + ver[f] for f in files if not re.match(r'assets/(c_(jaeger|magier|schurke|daemon)|layers\.js|lib/|m3d/(mage|rogue|archer|dh))', f)] + plain
json.dump({'v': ver, 'pre': pre, 'plain': plain}, open(os.path.join(ROOT, 'precache.json'), 'w'))
open(os.path.join(ROOT, 'sw.js'), 'w', encoding='utf8').write(sw)
print('Stand', BUILD, '· index.html', len(index) // 1024, 'KB ·', len(files), 'Dateien in assets, davon', len(pre), 'vorab gespeichert')
