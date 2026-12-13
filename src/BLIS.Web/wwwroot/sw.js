// BIS service worker: makes the web app installable as a desktop/phone app.
// The app is live (Blazor Server), so data always comes from the server; only the
// app shell (icons, css, fonts) is cached, plus an offline notice page.
const CACHE = 'bis-shell-v1';
const SHELL = ['/offline.html', '/app.css', '/app.js', '/images/logo.png', '/icons/icon-192.png', '/icons/icon-512.png'];

self.addEventListener('install', e => {
  e.waitUntil(caches.open(CACHE).then(c => c.addAll(SHELL)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', e => {
  e.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(k => k !== CACHE).map(k => caches.delete(k))))
    .then(() => self.clients.claim()));
});

self.addEventListener('fetch', e => {
  const req = e.request;
  const url = new URL(req.url);
  if (req.method !== 'GET' || url.origin !== location.origin || url.pathname.startsWith('/_blazor')) return;
  if (req.mode === 'navigate') {
    // Pages: always online; show the offline page when the server cannot be reached
    e.respondWith(fetch(req).catch(() => caches.match('/offline.html')));
    return;
  }
  if (SHELL.includes(url.pathname)) {
    // Shell files: network first, fall back to cache
    e.respondWith(fetch(req).then(r => { const copy = r.clone(); caches.open(CACHE).then(c => c.put(req, copy)); return r; })
      .catch(() => caches.match(req)));
  }
});
