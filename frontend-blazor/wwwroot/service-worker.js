// Activate immediately so the fetch handler takes effect on next visit
// (otherwise the old worker keeps controlling the page until all tabs close).
self.addEventListener('install', function () { self.skipWaiting(); });
self.addEventListener('activate', function (event) { event.waitUntil(self.clients.claim()); });

// Required by Chrome/Edge installability criteria: a service worker with a
// fetch handler. Network-only (no caching) so it works on simple data plans.
self.addEventListener('fetch', function () { });

self.addEventListener('push', function (event) {
    var data = { title: 'Bus Queue', body: '', url: '/' };
    try {
        if (event.data) data = event.data.json();
    } catch (e) {
        try { data.body = event.data ? event.data.text() : ''; } catch (e2) { }
    }
    event.waitUntil(
        self.registration.showNotification(data.title || 'Bus Queue', {
            body: data.body || '',
            icon: 'logo.jpg',
            badge: 'logo.jpg',
            tag: 'busqueue',
            renotify: true,
            data: { url: data.url || '/' }
        })
    );
});

self.addEventListener('notificationclick', function (event) {
    event.notification.close();
    var url = (event.notification.data && event.notification.data.url) || '/';
    event.waitUntil(
        clients.matchAll({ type: 'window', includeUncontrolled: true }).then(function (list) {
            for (var i = 0; i < list.length; i++) {
                if (list[i].url.indexOf(self.location.origin) === 0 && 'focus' in list[i]) {
                    list[i].navigate(url);
                    return list[i].focus();
                }
            }
            return clients.openWindow(url);
        })
    );
});
