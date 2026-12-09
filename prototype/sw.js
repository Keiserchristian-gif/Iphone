/* Speichert das Spiel auf dem Gerät: schneller Start und spielbar ohne Netz.
   Die Seite kommt immer frisch aus dem Netz (ohne Netz aus dem Speicher). Bilder und Töne tragen die Kennung
   ihres Inhalts in der Adresse (?v=…): eine gespeicherte Datei kann deshalb nie zu einem anderen Stand gehören.
   Ein neuer Service Worker übernimmt erst beim nächsten Start der App, nie mitten im Laden. */
const CACHE = 'runenmark-57f07bb3a3', ASSETS = 'runenmark-assets';
/* räumt auf: behält nur Dateien des aktuellen Stands; passende Dateien ohne Kennung werden übernommen statt neu geladen */
async function sync() {
  const c = await caches.open(ASSETS), now = await fetch('precache.json', { cache: 'no-store' }).then(r => r.json());
  const old = await c.match('versions.json').then(r => r ? r.json() : {}).catch(() => ({})), base = new URL('./', self.registration.scope).href, plain = new Set(now.plain);
  for (const q of await c.keys()) {
    const u = new URL(q.url); if (!u.href.startsWith(base)) continue; const f = u.pathname.slice(new URL(base).pathname.length), v = u.searchParams.get('v'), cur = now.v[f];
    if (f === 'versions.json' || f === 'precache-done') continue;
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
/* das Spiel lädt die übrigen Bilder und Töne nach, damit es auch ohne Netz läuft – aber nur, solange ein Menü offen ist
   (beim Spielen ließ das Nachladen die Bildrate auf dem iPhone einbrechen); „pcstop“ hält sofort an, später geht es weiter */
const nap = ms => new Promise(r => setTimeout(r, ms));
let busy = false, halt = false;
self.addEventListener('message', e => {
  if (e.data === 'pcstop') { halt = true; return; }
  if (e.data !== 'precache') return; halt = false; if (busy) return; busy = true;
  e.waitUntil((async () => {
    const c = await caches.open(ASSETS), done = await c.match('precache-done').then(r => r ? r.text() : '').catch(() => '');
    if (done === CACHE) return;
    const { now } = await sync(); let n = 0;
    for (const f of now.pre) { if (halt) return; if (await c.match(f)) continue; try { const r = await fetch(f); if (r.ok) await c.put(f, r); } catch (x) { return; } if (++n % 4 === 0) await nap(250); }
    await c.put('precache-done', new Response(CACHE));
  })().catch(() => {}).then(() => { busy = false; }));
});
self.addEventListener('fetch', e => {
  const u = new URL(e.request.url);
  if (e.request.method !== 'GET' || u.origin !== location.origin) return;
  if (e.request.mode === 'navigate') { e.respondWith(fetch(e.request).then(r => { const cp = r.clone(); caches.open(CACHE).then(c => c.put('./', cp)); return r; }).catch(() => caches.match('./'))); return; }
  if (u.pathname.endsWith('/precache.json') || u.pathname.endsWith('/sw.js')) return;
  const asset = u.pathname.indexOf('/assets/') >= 0;
  e.respondWith(caches.open(asset ? ASSETS : CACHE).then(c => c.match(e.request).then(hit => hit || fetch(e.request).then(r => { if (r.ok) c.put(e.request, r.clone()); return r; }).catch(x => c.match(e.request, { ignoreSearch: true }).then(alt => { if (alt) return alt; throw x; })))));
});
