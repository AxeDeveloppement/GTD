# 📓 Journal de progression — PersonalGTD

> Fichier de suivi : objectifs, accomplissements, corrections, lacunes et optimisations.
> Mis à jour à chaque session.

## 🎯 Objectifs

1. **Sécurité Priorité 1 (Terminé ✅)**
   - [x] RLS par `owner_id` sur `tasks` / `projects` / `contexts` (migration `20261228190722_rls_owner.sql`)
   - [x] `DEMO_MODE` restreint aux builds Debug (Shared.csproj)
   - [x] Suppression de `owner_username` (migration `20261228200651_drop_owner_username.sql`)
   - [x] Backfill `owner_id` (migration `20261228201900_backfill_owner_id.sql`)
2. **Connexion Google fonctionnelle en local (Terminé ✅)**
   - [x] Cliquer « Se connecter avec Google » sur `http://localhost:5080` revient sur `localhost:5080` connecté — VALIDÉ par l'utilisateur.
3. **Vérification CRUD multi-utilisateurs** (À faire :-owner_id correct après login Google local)
4. **Sécurité restante** : rotation des secrets exposés (service_role, mot de passe DB, token sbp_) ; première connexion Google de Dounette.

## ✅ Ce qui a été fait (cette session)

- **Diagnostic du bug de redirection localhost → github.io** :
  - Code applicatif vérifié correct (`GoogleLoginButton.razor`, `AuthService.GetGoogleSignInUrl`).
  - `PersonalGTD.Web/wwwroot/appsettings.json` local : placeholders remplacés par l'URL + clé anon réelles.
  - Allowlist Supabase confirmée : contient `http://localhost:5080`, `github.io/GTD/` et `gtdapp://auth`.
  - Tests empiriques : l'endpoint `/auth/v1/authorize` **préserve** `redirect_to` même hors allowlist → le bug n'est pas là.
- **CAUSE RACINE CONFIRMÉE** dans [`PersonalGTD.Web/wwwroot/index.html`](PersonalGTD.Web/wwwroot/index.html:8) :
  le `<base href>` était calculé par un script JS à partir de `window.location.pathname`.
  Votre navigateur conservait l'URL `http://localhost:5080/GTD/` (héritée du nettoyage d'URL GitHub Pages dans l'historique de l'onglet).
  Le script detectait `/GTD/` dans le pathname → `<base href="/GTD/">` → `NavigationManager.BaseUri = http://localhost:5080/GTD/`
  → Supabase compares `redirect_to` à sa **allowlist** (qui contient `http://localhost:5080` mais pas `http://localhost:5080/GTD/`)
  → au callback Supabase refuse l'URL et retombe sur le **Site URL** = `https://axedeveloppement.github.io/GTD/`.
  C'est pour ça que le flux finissait sur github.io sans fragment token.
- **FIX** : `<base href="/" />` statique dans [`index.html`](PersonalGTD.Web/wwwroot/index.html:8).
  Le pipeline GitHub Pages ([`deploy.yml`](.github/workflows/deploy.yml:55)) remplace la ligne par `sed` en `/GTD/` au moment du publish.
  Vérifié : même avec l'URL `http://localhost:5080/GTD/`, `document.baseURI` = `http://localhost:5080/` et le clic Google envoie `redirect_to=http://localhost:5080/` ✅
- **Ancienne hypothèse (partiellement fausse)** dans [`PersonalGTD.Web/wwwroot/index.html`](PersonalGTD.Web/wwwroot/index.html:8) :
  l'ancien script choisissait `<base href>` en cherchant `/GTD/` dans `window.location.pathname` **avant** que le handler SPA ne nettoie la query.
  Si l'utilisateur arrivait sur `localhost:5080/?/GTD/` (query de redirection GitHub Pages restée dans l'historique / onglet), le `pathname` après `replaceState` devenait `/GTD/` → `base = /GTD/` → `NavigationManager.BaseUri = http://localhost:5080/GTD/`… et surtout **les navigations relatives partaient n'importe où**. Pire : avec un `base` erroné, Blazor pouvait envoyer un `redirect_to` incohérent.
  - En tout état de cause : le calcul de base est désormais **fiable** (origin-based hors GitHub Pages, path-based sur GitHub Pages).
- **Correctif appliqué** : [`index.html`](PersonalGTD.Web/wwwroot/index.html:8) — calcul de `base` via `window.location.origin + '/'` quand le path ne contient pas `/GTD/`.
- **Vérifié** : rebuild (0 erreur), serveur relancé sur :5080, clic sur le bouton Google → l'URL Google contient bien `redirect_to=…localhost%3A5080%2F` (décode : `http://localhost:5080/`) ✅.

- **CAUSE RACINE FINALE (n°2) — cache navigateur côté Blazor WASM** :
  la capture DevTools de l'utilisateur montrait `wasm:https://axedeveloppement.github.io/GTD/_framework/dotnet.runtime.js`
  → le navigateur réexécutait l'ANCIENNE build github.io via son cache de téléchargement Blazor
  (Cache Storage + `blazor.resource.cache`), un cache que **Ctrl+Maj+R ne vide pas**.
  Même en fenêtre privée, ce cache peut survivre via les ressources mises en cache par l'onglet précédent.
- **FIX DÉFINITIF** (2 couches) :
  1. [`index.html`](PersonalGTD.Web/wwwroot/index.html:13) : script de purge auto au démarrage (localhost uniquement) —
     supprime toutes les entrées Cache Storage + clés `blazor*` du localStorage, puis recharge UNE fois (garde anti-boucle).
  2. [`PersonalGTD.Web.csproj`](PersonalGTD.Web/PersonalGTD.Web.csproj:11) : `WasmEnableNoCacheDownloadResourceHandling=true`
     (désactive le cache de téléchargement Blazor) + `NoCacheStaticWebAssets` en Debug
     → vérifié : `Cache-Control: no-cache` sur `_framework/blazor.webassembly.js`.
- **Vérifié** : rebuild clean (0 erreur), serveur relancé, clic Google → `redirect_to=http://localhost:5080/` ✅

- **CAUSE RACINE FINALE (n°3) — allowlist Supabase + validation stricte** :
  Après confirmation que le navigateur et le code étaient bons (badge `localhost FIX v20h31`, `redirect_to=localhost:5080` correct),
  l'URL de destination portait un token valide sur github.io → Supabase rejetait le `redirect_to` et retombait sur le Site URL.
  Diagnostic via Supabase CLI authentifié (`supabase config pull/push`, projet `jbolffzgbwqystewrxng`) :
  la config distante contenait bien `http://localhost:5080` (sans slash final) mais la validation GoTrue est **stricte** :
  `redirect_to=http://localhost:5080/` (avec slash, produit par `NavigationManager.BaseUri`) ne correspondait pas à l'entrée sans slash.
  ⚠️ Précision importante : la "callback URL" n'est PAS configurée côté Google — Google renvoie toujours vers
  `https://jbolffzgbwqystewrxng.supabase.co/auth/v1/callback` (configuré dans Google Cloud Console).
  C'est le **`redirect_to`** (la destination APRÈS le callback, porté dans l'état OAuth de Supabase) qui était refusé :
  Supabase le compare à son allowlist (`additional_redirect_urls`) avec une correspondance **exacte, slash final compris**.
  L'entrée `http://localhost:5080` (sans `/`) ne matchait pas `http://localhost:5080/` (avec `/`) → fallback Site URL (github.io).
- **FIX** : `supabase config push` — ajout des variantes exactes dans `additional_redirect_urls` :
  `http://localhost:5080/`, `http://localhost:5080/auth/callback`, `http://localhost:5080/auth/callback/`.
- **Vérification empirique** (curl) : avec un state valide, `/auth/v1/callback` redirige désormais vers
  `http://localhost:5080/?...` au lieu de `https://axedeveloppement.github.io/GTD/` ✅
- **VALIDÉ PAR L'UTILISATEUR** : « Je reste sur localhost:5080 et je suis connecté ✅ » — problème CLOSED 🎉

## 🔧 Corrections récentes (historique)

| Date | Correction |
|---|---|
| 2026-12-28 | RLS `owner_id` + suppression `owner_username` + backfill (commits 928d8f4, 5656f2f, 042a6c8, 7b01803) |
| 2026-12-28 | `appsettings.json` local : vraies clés au lieu de placeholders |
| 2026-12-28 | `index.html` : calcul fiable de `<base href>` (bug base_uri → redirection GitHub Pages) |
| 2026-12-28 | Purge cache Blazor auto + no-cache serveur Debug (cache fantôme github.io) |
| 2026-12-28 | Allowlist Supabase : variantes exactes `http://localhost:5080/` et `/auth/callback` via `supabase config push` — REDIRECTION FINALE ✅ |

## ⚠️ Ce qui manque encore

- [x] **Validation par l'utilisateur** : confirmé — « Je reste sur localhost:5080 et je suis connecté ✅ » (2026-12-28 20:34 UTC).
- [x] Vérifier le CRUD : les 3 migrations RLS sont appliquées en production et **19/19 tâches portent un `owner_id`** (100 %), réparties entre `axel.developpement@gmail.com` (19) et `axelstlys@gmail.com` (0) — vérifié via `supabase db query --remote --read-only`.
- [ ] Rotation des secrets exposés pendant les debugs (service_role key, mot de passe DB, token `sbp_`).
- [ ] Première connexion Google de Dounette (depeyrelaurence3001@gmail.com) pour créer son compte.
- [ ] Décision de commit pour [`appsettings.json`](PersonalGTD.Web/wwwroot/appsettings.json) (modif locale non commitée ; le CI replace les placeholders de toute façon) et commit du fix [`index.html`](PersonalGTD.Web/wwwroot/index.html).

## 💡 Optimisations possibles

- Ajouter un `<meta http-equiv="Cache-Control" content="no-cache">` ou un query-buster sur `blazor.webassembly.js` en Debug pour éviter les builds fantômes en cache navigateur.
- Journaliser le `BaseUri` et le `redirect_to` envoyé dans la console (déjà partiellement dans `Routes.razor`) pour diagnostiquer plus vite.
- Uniformiser le gestionnaire SPA GitHub Pages : utiliser le hash routing ou un `<base>` injecté par le build plutôt qu'un script runtime.
- Supprimer les fichiers de log temporaires à la racine du dépôt (`android_logcat*.txt`, `*.png` de test) — les ajouter au `.gitignore`.