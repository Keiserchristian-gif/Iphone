/* Speichert das Spiel auf dem Gerät: schneller Start und spielbar ohne Netz. Jeder neue Stand bekommt einen eigenen Speicher. */
const CACHE = 'runenmark-36f4f016ec';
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
