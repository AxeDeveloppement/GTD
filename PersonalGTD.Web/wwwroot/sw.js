/* ============================================================
   Service Worker « Mon organiseur GTD » — PWA installable
   Stratégie :
   - Navigation (documents HTML) : network-first avec repli sur le
     cache (« app shell »). En cas de coupure réseau, on sert la
     dernière page visitée ; Blazor WASM prend le relais côté SPA.
   - Ressources statiques (_framework, css, js, icônes) :
     cache-first + revalidation en arrière-plan. La couverture
     hors-ligne complète exige AU MOINS une visite en ligne
     après installation (les .wasm sont capturés à la volée).
   - v4 : LECTURES SUPABASE CONSULTATIVES MISES EN CACHE
     (« offline data »). Les appels REST GET (tables tasks/projects/
     contexts/review_state) sont capturés à la volée ; en cas de
     coupure réseau, le SW sert la dernière copie connue au lieu
     d'une erreur (l'app affiche alors des données « en date »).
     Les ÉCRITURES (POST/PATCH/DELETE) et les requêtes d'authentification
     ne sont JAMAIS mises en cache.
   Note .NET 10 : il n'existe plus de blazor.boot.json (le runtime
   Blazor résout ses ressources sans manifeste) — on pré-cache donc
   les cibles fixes connues (loader + données ICU) et la capture à la
   volée accumule les .wasm à la 1re visite en ligne.
   Versionnage : incrémenter CACHE_VERSION pour purger l'ancien cache.
   ============================================================ */
/* v6 : purge complète des caches (cause « 1re consultation vide »).
   v8 : renommage « Mon organiseur » + manifest réseau d'abord.
   v9 : URGENT — /_framework/ (fichiers .NET avec SRI integrity) passe en
   network-first. Le cache-first servait des .wasm périmés → digest SRI
   invalide → « Failed to find a valid digest » → app bloquée au démarrage. */
const CACHE_VERSION = 'gtd-pwa-v9';
const SHELL_CACHE = `${CACHE_VERSION}-shell`;
const ASSET_CACHE = `${CACHE_VERSION}-assets`;
const DATA_CACHE = `${CACHE_VERSION}-data`;
const PRECACHE = ['./', './manifest.webmanifest', './icon-192.png', './icon-512.png'];
/* Cibles fixes du runtime Blazor (noms stables entre les builds). */
const BOOT_LOADER = '_framework/blazor.webassembly.js';
const ICU_NO_CJK = '_framework/icudt_no_CJK.dat';
const ICU_EFIGS = '_framework/icudt_EFIGS.dat';
/* Supabase : tout passe par supabase.co (prod + instance locale via hostnames). */
const SUPABASE_HOST = 'supabase.co';

/* Pré-cache minimal à l'install : le loader + les données ICU, en tolérant
   les 404 (addAll est atomique : un seul échec ferait tomber tout l'install).
   Les .wasm de l'app seront capturés par stale-while-revalidate. */
async function precacheRuntimeCore() {
    const base = new URL('./', self.location).href;
    const urls = [base + BOOT_LOADER, base + ICU_NO_CJK, base + ICU_EFIGS];
    const cache = await caches.open(ASSET_CACHE);
    await Promise.all(urls.map((u) =>
        fetch(u).then(
            (res) => { if (res && res.status === 200) cache.put(u, res); },
            () => null
        )
    ));
}

self.addEventListener('install', (event) => {
    event.waitUntil(
        Promise.all([
            caches.open(SHELL_CACHE).then((cache) => cache.addAll(PRECACHE)),
            precacheRuntimeCore()
        ]).then(() => self.skipWaiting())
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

/* Appels API Supabase : GET consultatif uniquement (jamais auth,
   jamais les écritures). On renvoie toujours le réseau en priorité ;
   en cas d'échec réseau on sert le cache, et on capture chaque réponse
   réussie pour les prochaines coupures. */
function isSupabaseDataGet(req, url) {
    if (req.method !== 'GET') return false;
    if (!url.hostname.endsWith(SUPABASE_HOST)) return false;
    // Exclusions : authentification et routes non-table (données sensibles/instables).
    if (url.pathname.includes('/auth/')) return false;
    // N'intercepter que les requêtes REST de tables (PostgREST) : /rest/v1/<table>…
    if (!url.pathname.startsWith('/rest/v1/')) return false;
    return true;
}

self.addEventListener('fetch', (event) => {
    const req = event.request;
    if (req.method !== 'GET' && req.method !== 'HEAD') return;

    const url = new URL(req.url);

    // Flux OAuth : jamais intercepté (tokens).
    if (req.url.includes('access_token=')) return;

    // API Supabase : network-first + capture des GET consultatifs.
    if (url.hostname.endsWith(SUPABASE_HOST)) {
        if (!isSupabaseDataGet(req, url)) return; // réseau direct (auth, POST, PATCH, DELETE…)
        event.respondWith(
            fetch(req)
                .then(async (res) => {
                    if (res && res.ok) {
                        const copy = res.clone();
                        caches.open(DATA_CACHE).then((c) => c.put(req, copy)).catch(() => {});
                    }
                    return res;
                })
                .catch(async () => {
                    // Réseau KO → dernière copie connue (réponse « en date »).
                    const hit = await caches.match(req);
                    if (hit) return hit;
                    // Aucune copie : liste vide (PostgREST renverrait sinon 401/0 lignes)
                    // → l'app affiche un état vide plutôt qu'une erreur.
                    return new Response(JSON.stringify([]), {
                        status: 200,
                        headers: { 'Content-Type': 'application/json' }
                    });
                })
        );
        return;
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

    // Ressources statiques : cache-first avec revalidation en arrière-plan.
    // (cache-first et non stale-while-revalidate : en mode hors ligne, SWR
    // attend la réponse réseau qui échoue TOUJOURS avant de servir le cache
    // → 1re requête hors ligne ratée, ex. favicon.png ERR_FAILED.)
    const isStatic =
        url.pathname.startsWith('/_content/') ||
        /\.(css|js|png|woff2?|ttf|webmanifest|json)$/.test(url.pathname);

    /* ⚠️ /_framework/ (fichiers .NET : blazor.webassembly.js, dotnet.js, .wasm,
       icudt…) est EXCLU du cache-first : chaque fichier porte un attribut
       integrity SRI. Sert un fichier en cache alors que le loader correspondants
       a changé → « Failed to find a valid digest in the 'integrity' attribute »
       → l'application ne démarre plus du tout. Ces fichiers sont servis
       network-first (le HTTP cache du navigateur fait le travail de repli). */
    if (url.pathname.startsWith('/_framework/')) {
        event.respondWith(
            fetch(req).catch(async () => (await caches.match(req)) || Response.error())
        );
        return;
    }

    if (isStatic) {
        // manifest.webmanifest : TOUJOURS réseau d'abord (jamais de cache-first) —
        // le nom affiché à l'installation vient de là ; un cache pérenne
        // empêcherait le nouveau nom d'apparaître après redéploiement.
        if (url.pathname.endsWith('manifest.webmanifest')) {
            event.respondWith(
                fetch(req)
                    .then((res) => {
                        if (res && res.status === 200) {
                            const copy = res.clone();
                            caches.open(ASSET_CACHE).then((c) => c.put(req, copy)).catch(() => {});
                        }
                        return res;
                    })
                    .catch(async () => (await caches.match(req)) || Response.error())
            );
            return;
        }
        event.respondWith(
            caches.open(ASSET_CACHE).then(async (cache) => {
                const hit = await cache.match(req);
                if (hit) {
                    // Rafraîchissement en arrière-plan (la version neuve sera
                    // servie à la visite suivante).
                    fetch(req)
                        .then((res) => { if (res && res.status === 200) cache.put(req, res.clone()); })
                        .catch(() => null);
                    return hit;
                }
                const network = await fetch(req).catch(() => null);
                if (network && network.status === 200) cache.put(req, network.clone());
                return network || Response.error();
            })
        );
    }
});