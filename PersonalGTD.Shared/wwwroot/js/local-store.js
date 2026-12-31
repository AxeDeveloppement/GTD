// LocalStore — cache local-first des données GTD via IndexedDB (phase 2).
//
// Rôle dans l'architecture « option 1 » (cloud partagé + local-first) :
//  - Base IndexedDB unique "gtd_local" (v1), object store "kv" par namespace.
//  - Chaque namespace = une collection + une clé "__meta__" (objet JSON libre,
//    ex. { lastSync : ISO8601 } pour le SyncEngine — phase 3).
//  - API complète promise-based (open/put/get/getAll/remove/setMeta/getMeta/clear)
//    appelée depuis C# via JSRuntime.InvokeAsync<IJSVoidResult>(...).AsTask().
//  - Toute erreur est avalée et renvoie un résultat vide/null : le cache local
//    ne doit jamais casser l'app (dégradation = comme si le cache était vide).
//
// Chargé via <script src="_content/PersonalGTD.Shared/js/local-store.js">
// dans index.html (Web). Android/WebView ne le charge pas → IsAvailable=false
// et les services locaux retombent sur le comportement actuel.
(function () {
    'use strict';

    var DB_NAME = 'gtd_local';
    var DB_VERSION = 1;
    var STORE = 'kv';
    var META_KEY = '__meta__';

    var dbPromise = null;

    function openDb() {
        if (typeof indexedDB === 'undefined') return Promise.reject(new Error('indexedDB indisponible'));
        if (!dbPromise) {
            dbPromise = new Promise(function (resolve, reject) {
                var req = indexedDB.open(DB_NAME, DB_VERSION);
                req.onupgradeneeded = function () {
                    var db = req.result;
                    if (!db.objectStoreNames.contains(STORE)) {
                        db.createObjectStore(STORE);
                    }
                };
                req.onsuccess = function () { resolve(req.result); };
                req.onerror = function () { reject(req.error || new Error('open IndexedDB échoué')); };
            });
        }
        return dbPromise;
    }

    function tx(mode, fn) {
        return openDb().then(function (db) {
            return new Promise(function (resolve, reject) {
                var t = db.transaction(STORE, mode);
                var store = t.objectStore(STORE);
                var result;
                try {
                    result = fn(store);
                } catch (e) { reject(e); return; }
                t.oncomplete = function () { resolve(result); };
                t.onerror = function () { reject(t.error); };
                t.onabort = function () { reject(t.error || new Error('transaction annulée')); };
            });
        });
    }

    window.__gtdLocalStore = {
        // Écrit une valeur (clé → valeur JSON-sérialisable).
        put: function (ns, key, value) {
            return tx('readwrite', function (store) {
                store.put(value, ns + '|' + key);
            }).then(function () { return true; });
        },

        // Lit une valeur ; null si absente.
        get: function (ns, key) {
            return new Promise(function (resolve) {
                openDb().then(function (db) {
                    var req = db.transaction(STORE, 'readonly').objectStore(STORE).get(ns + '|' + key);
                    req.onsuccess = function () { resolve(req.result === undefined ? null : req.result); };
                    req.onerror = function () { resolve(null); };
                }).catch(function () { resolve(null); });
            });
        },

        // Lit toutes les valeurs d'un namespace (sans la méta).
        getAll: function (ns) {
            return new Promise(function (resolve) {
                openDb().then(function (db) {
                    var values = [];
                    var req = db.transaction(STORE, 'readonly').objectStore(STORE).openCursor(IDBKeyRange.bound(ns + '|', ns + '|~'));
                    req.onsuccess = function (e) {
                        var cursor = e.target.result;
                        if (cursor) {
                            if (cursor.key !== ns + '|' + META_KEY) values.push(cursor.value);
                            cursor.continue();
                        } else {
                            resolve(values);
                        }
                    };
                    req.onerror = function () { resolve(values); };
                }).catch(function () { resolve([]); });
            });
        },

        // Supprime une clé d'un namespace.
        remove: function (ns, key) {
            return tx('readwrite', function (store) {
                store.delete(ns + '|' + key);
            }).then(function () { return true; });
        },

        // Écrit la méta d'un namespace (clé fixe __meta__).
        setMeta: function (ns, meta) {
            return window.__gtdLocalStore.put(ns, META_KEY, meta);
        },

        // Lit la méta d'un namespace ; null si absente.
        getMeta: function (ns) {
            return new Promise(function (resolve) {
                openDb().then(function (db) {
                    var req = db.transaction(STORE, 'readonly').objectStore(STORE).get(ns + '|' + META_KEY);
                    req.onsuccess = function () { resolve(req.result === undefined ? null : req.result); };
                    req.onerror = function () { resolve(null); };
                }).catch(function () { resolve(null); });
            });
        },

        // Vide un namespace (utilisé au logout / changement d'utilisateur).
        clearNamespace: function (ns) {
            return new Promise(function (resolve) {
                openDb().then(function (db) {
                    var t = db.transaction(STORE, 'readwrite');
                    var store = t.objectStore(STORE);
                    var req = store.openCursor(IDBKeyRange.bound(ns + '|', ns + '|~'));
                    req.onsuccess = function (e) {
                        var cursor = e.target.result;
                        if (cursor) {
                            store.delete(cursor.key);
                            cursor.continue();
                        }
                    };
                    t.oncomplete = function () { resolve(true); };
                    t.onerror = function () { resolve(false); };
                }).catch(function () { resolve(false); });
            });
        }
    };
})();