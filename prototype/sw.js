/* Speichert das Spiel auf dem Gerät: schneller Start und spielbar ohne Netz.
   Die Seite selbst liegt in einem Speicher je Stand; Bilder und Töne bleiben über Updates hinweg erhalten
   und werden nur neu geladen, wenn sich die einzelne Datei geändert hat. */
const CACHE = 'runenmark-1c76b21b8f', ASSETS = 'runenmark-assets';
/* gleicht die gespeicherten Dateien mit der aktuellen Liste ab und wirft Veraltetes weg */
async function sync() {
  const c = await caches.open(ASSETS), now = await fetch('precache.json', { cache: 'no-store' }).then(r => r.json());
  const old = await c.match('versions.json').then(r => r ? r.json() : {}).catch(() => ({}));
  for (const f in old) if (old[f] !== now.v[f]) await c.delete(f);
  await c.put('versions.json', new Response(JSON.stringify(now.v), { headers: { 'content-type': 'application/json' } }));
  return { c, now };
}
self.addEventListener('install', e => { self.skipWaiting(); e.waitUntil(caches.open(CACHE).then(c => c.addAll(['./', 'manifest.webmanifest']).catch(() => {}))); });
self.addEventListener('activate', e => { e.waitUntil(caches.keys().then(ks => Promise.all(ks.filter(k => k !== CACHE && k !== ASSETS).map(k => caches.delete(k)))).then(() => sync().catch(() => {})).then(() => self.clients.claim())); });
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
  e.respondWith(caches.open(asset ? ASSETS : CACHE).then(c => c.match(e.request).then(hit => hit || fetch(e.request).then(r => { if (r.ok) c.put(e.request, r.clone()); return r; }))));
});
