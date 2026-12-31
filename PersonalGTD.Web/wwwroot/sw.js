/* ============================================================
   Service Worker « Mon organiseur GTD » — PWA installable
   Stratégie :
   - Navigation (documents HTML) : network-first avec repli sur le
     cache (« app shell »). En cas de coupure réseau, on sert la
     dernière page visitée ; Blazor WASM prend le relais côté SPA.
   - Ressources statiques (_framework, css, js, icônes) :
     stale-while-revalidate → instantané au 2e chargement,
     rafraîchi en arrière-plan.
   - JAMAIS mis en cache : appels Supabase (supabase.co) et le
     flux OAuth (access_token) — données live obligatoires.
   Versionnage : incrémenter CACHE_VERSION pour purger l'ancien cache.
   ============================================================ */
/* v2 : purge des caches périmés (CSS qui cassait l'affichage mobile :
   sidebar masquée par le contenu, titre du header en absolu). */
const CACHE_VERSION = 'gtd-pwa-v2';
const SHELL_CACHE = `${CACHE_VERSION}-shell`;
const ASSET_CACHE = `${CACHE_VERSION}-assets`;
const PRECACHE = ['./', './manifest.webmanifest', './icon-192.png', './icon-512.png'];

self.addEventListener('install', (event) => {
    event.waitUntil(
        caches.open(SHELL_CACHE)
            .then((cache) => cache.addAll(PRECACHE))
            .then(() => self.skipWaiting())
    );
});

self.addEventListener('activate', (event) => {
    event.waitUntil(
        caches.keys().then((keys) =>
            Promise.all(
                keys
                    .filter((k) => !k.startsWith(CACHE_VERSION))
                    .map((k) => caches.delete(k))
            )
        ).then(() => self.clients.claim())
    );
});

self.addEventListener('fetch', (event) => {
    const req = event.request;
    if (req.method !== 'GET') return;

    const url = new URL(req.url);

    // Exclusions absolues : OAuth/token et API live — jamais cachées.
    if (req.url.includes('access_token=') ||
        req.url.includes('supabase.co') ||
        req.url.includes('localhost:54321')) {
        return; // réseau direct, pas d'interception
    }

    // Documents HTML : network-first, repli cache (navigation offline).
    if (req.mode === 'navigate') {
        event.respondWith(
            fetch(req)
                .then((res) => {
                    const copy = res.clone();
                    caches.open(SHELL_CACHE).then((c) => c.put(req, copy));
                    return res;
                })
                .catch(() =>
                    caches.match(req).then((hit) =>
                        hit || caches.match('./') || caches.match('./index.html')
                    )
                )
        );
        return;
    }

    // Ressources statiques : stale-while-revalidate.
    const isStatic =
        url.pathname.startsWith('/_framework/') ||
        url.pathname.startsWith('/_content/') ||
        /\.(css|js|png|woff2?|ttf|webmanifest|json)$/.test(url.pathname);

    if (isStatic) {
        event.respondWith(
            caches.open(ASSET_CACHE).then(async (cache) => {
                const hit = await cache.match(req);
                const network = fetch(req)
                    .then((res) => {
                        if (res && res.status === 200) cache.put(req, res.clone());
                        return res;
                    })
                    .catch(() => null);
                return hit || (await network) || Response.error();
            })
        );
    }
});