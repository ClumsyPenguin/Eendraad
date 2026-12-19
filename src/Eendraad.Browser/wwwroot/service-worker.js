// Offline support for the browser app.
//
// - The page, main.js and the manifest are fetched from the network first (the cached copy is only the fallback when offline), so a new
//   deployment is never mixed with an old page.
// - Everything else on this origin (the .NET runtime and assemblies, pdf.js, fonts, pictures) is served from the cache first and added to it
//   the first time it is loaded. The files of the runtime carry a content hash in their name, so a cached copy is always the right one.
// - The cache is named after the build. A new worker (a new deployment) starts a new cache and removes the old ones when it takes over,
//   which happens the next time the app is opened with no old tab left, so an edit in progress is never reloaded under you.
// __BUILD_ID__ is replaced by the Pages workflow; during development the worker is not registered (see main.js).
// Avalonia's own worker streams large downloads to the browser. Only one worker can own a scope, so it is included here. Its fetch handler
// runs first and only answers the addresses it was given; everything else falls through to the handler below.
importScripts('./avalonia-sw.js');

const CACHE = 'eendraad-__BUILD_ID__';
const SHELL = ['./', 'main.js', 'app.css', 'manifest.webmanifest', 'favicon.ico', 'icon-192.png', 'icon-512.png'];
const NETWORK_FIRST = new Set(['', 'index.html', 'main.js', 'manifest.webmanifest', 'service-worker.js']);

self.addEventListener('install', event => {
  event.waitUntil(caches.open(CACHE).then(cache => cache.addAll(SHELL)));
});

self.addEventListener('activate', event => {
  event.waitUntil((async () => {
    for (const key of await caches.keys()) if (key.startsWith('eendraad-') && key !== CACHE) await caches.delete(key);
    await self.clients.claim();
  })());
});

self.addEventListener('message', event => {
  if (event.data?.type !== 'cache-loaded') return;
  event.waitUntil((async () => {
    const cache = await caches.open(CACHE);
    for (const url of event.data.urls) {
      const u = new URL(url);
      if (u.origin !== self.location.origin || u.pathname.endsWith('/service-worker.js') || await cache.match(url)) continue;
      try { const response = await fetch(url); if (response.status === 200) await cache.put(url, response); } catch { /* not cached: it is fetched again when needed */ }
    }
  })());
});

self.addEventListener('fetch', event => {
  const request = event.request;
  if (request.method !== 'GET') return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  const name = url.pathname.slice(new URL('./', self.location.href).pathname.length);
  event.respondWith(NETWORK_FIRST.has(name) || request.mode === 'navigate' ? networkFirst(request) : cacheFirst(request));
});

async function networkFirst(request) {
  const cache = await caches.open(CACHE);
  try {
    const fresh = await fetch(request);
    if (fresh.ok) cache.put(request, fresh.clone());
    return fresh;
  } catch (error) {
    const cached = await cache.match(request, { ignoreSearch: true }) || (request.mode === 'navigate' ? await cache.match('./') : undefined);
    if (cached) return cached;
    throw error;
  }
}

async function cacheFirst(request) {
  const cache = await caches.open(CACHE);
  const cached = await cache.match(request);
  if (cached) return cached;
  const fresh = await fetch(request);
  if (fresh.ok && fresh.status === 200) cache.put(request, fresh.clone());
  return fresh;
}
