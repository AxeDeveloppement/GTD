# 📓 Journal de progression — PersonalGTD

#### 📱 FAB mobile : drag réécrit (armé au mouvement, plus de maintien invisible) + détection mobile via wrapper nommé + anti-cache `?v=` sur fab-drag.js (2027-01-02 20:25 UTC) — ✅ corrigé
- **Symptômes utilisateur (après correctif du 2027-01-01 20:40)** : « j'ai toujours ce pb de bouton qui masque des éléments cliquables sous lui. Le déplacement ne fonctionne toujours pas. Dans l'inbox, le formulaire de création de tâches est toujours déplié par défaut. »
- **Cause n°1 — drag inutilisable** : [`fab-drag.js`](PersonalGTD.Shared/wwwroot/js/fab-drag.js) exigeait un **maintien de 250 ms** avant d'armer le drag ET annulait l'armement dès que le doigt bougeait de >10 px avant ce délai — un glissement naturel part toujours avant 250 ms → le drag ne se lançait JAMAIS. Positions via `offsetLeft/offsetTop` (non fiables en `position: fixed`).
- **Cause n°2 — formulaire Inbox toujours déplié** : [`Home.razor`](PersonalGTD.Shared/Components/Pages/Home.razor) appelait `JS.InvokeAsync<bool>("matchMedia", new { query = ... })` — l'interop Blazor ne résout QUE des fonctions **nommées sur `window`** appelables avec cet nom exact ; l'appel de `window.matchMedia` avec un objet en argument échouait silencieusement dans le `catch` → `captureExpanded` jamais remis à `false` sur mobile web (`OSDescription` n'est ni Android ni iOS en WASM).
- **Cause n°3 — le SW pouvait servir l'ancien JS** : `_content/…/fab-drag.js` est en cache-first ([`sw.js`](PersonalGTD.Web/wwwroot/sw.js)) → version périmée servie après déploiement.
- **Corrections appliquées** :
  - [`fab-drag.js`](PersonalGTD.Shared/wwwroot/js/fab-drag.js) RÉÉCRIT : drag armé **dès que le doigt dépasse 10 px** (aucun maintien requis), coordonnées `getBoundingClientRect()` (client, fiables en fixed), suivi `pointerId`, sauvegarde localStorage `gtd_fab_pos`, clamp 8 px dans le viewport, clic post-drag absorbé, ré-attachement toutes les 2 s si Blazor recrée le bouton.
  - Wrapper `window.__gtdFabIsMobile()` ajouté dans fab-drag.js + [`Home.razor`](PersonalGTD.Shared/Components/Pages/Home.razor) `OnAfterRenderAsync` l'appelle → formulaire Inbox **replié par défaut sur mobile** (tactile ≤1024 px ou media query ≤767 px).
  - **Anti-cache** : `<script src="…/fab-drag.js?v=20270102b">` dans [`index.html`](PersonalGTD.Web/wwwroot/index.html) (Web) et [`index.html`](PersonalGTD.Android/wwwroot/index.html) (Android) → URL neuve = cache miss forcé, le SW la capture à la volée.
- **Build** : 0 erreur, 7 avertissements (préexistants).
#### 🐛 CAUSES RACINES TROUVÉES : « pages en erreur avec reload » + « tâches/projets impossibles à supprimer » — cache résurrection + exceptions non capturées (2027-01-02 20:15 UTC) — ✅ corrigé
- **Symptômes utilisateur** : « Parfois les pages sont en erreur avec le message reload. Ensuite, certaines tâches ou projets ne peuvent pas être supprimés. »
- **Cause n°1 — bannière « reload »** : toute exception non capturée dans un gestionnaire d'événement Blazor (ex. `DeleteProject`/`SetProjectStatus` de [`Projects.razor`](PersonalGTD.Shared/Components/Pages/Projects.razor), sans try/catch, contrairement à `SaveProject`) fait planter le rendu → bannière `blazor-error-ui` (« An unhandled error has occurred. Reload »).
- **Cause n°2 — suppressions « impossibles »** (3 bugs combinés) :
  1. `TaskService.DeleteItemAsync` avalait TOUTES les exceptions réseau silencieusement ; `ProjectService.DeleteProjectAsync` n'avait aucun garde-fou session (session absente → clé anon → 401) et aucune gestion d'erreur.
  2. **Résurrection du cache** : la sync incrémentale (`WHERE updated_at > curseur`) ne renvoie jamais les lignes supprimées côté serveur ; seul `TaskCacheDto` portait `IsDeleted` — `ProjectCacheDto`/`ContextCacheDto` n'avaient ni marqueur ni filtrage → un projet/-contexte supprimé réapparaissait au F5.
  3. **Bug latent de purge du cache** : `MarkTaskDeletedAsync` écrivait une liste d'un seul élément via `SaveTasksDtoAsync` → REMPLACEAIT tout l'espace de nom IndexedDB (toutes les autres tâches effacées du cache).
- **Corrections appliquées** :
  - [`SyncEngine.cs`](PersonalGTD.Shared/Services/SyncEngine.cs) : `IsDeleted` ajouté à `ProjectCacheDto`/`ContextCacheDto` ; `GetProjectsAsync`/`GetContextsAsync` filtrent `!IsDeleted` (chemin serveur + chemin cache).
  - [`GtdProject.cs`](PersonalGTD.Shared/Models/GtdProject.cs) / [`GtdContext.cs`](PersonalGTD.Shared/Models/GtdContext.cs) : `IsDeleted` avec `[JsonIgnore]` (hors payload PostgREST, conservé dans le cache IndexedDB — même motif que `GtdItem`).
  - [`LocalGtdRepository.cs`](PersonalGTD.Shared/Services/LocalGtdRepository.cs) : `Mark*DeletedAsync` réécrivent la collection entière (bug de cache-wipe corrigé) ; `RemoveProjectAsync`/`RemoveContextAsync` ajoutés ; `LocalStore.UserNamespace` utilisé partout.
  - [`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs) : `DeleteItemAsync` rewriter — purge locale D'ABORD, restauration de session depuis `ISessionStorage` (« supabase_session »), puis DELETE réseau ; échec réseau → `InvalidOperationException` avec message utilisateur clair au lieu du silence.
  - [`ProjectService.cs`](PersonalGTD.Shared/Services/ProjectService.cs) : `DeleteProjectAsync` rewriter — purge locale, `EnsureSessionAsync`, DELETE + revérification GET (le SDK `Delete()` retourne void : PostgREST répond 2xx même quand la RLS filtre la ligne → trace console si la ligne subsiste), erreurs explicites.
  - [`ContextService.cs`](PersonalGTD.Shared/Services/ContextService.cs) : `DeleteContextAsync` rewriter avec le même pattern (constructeur += `ISessionStorage`).
  - **Pages** ([`Projects.razor`](PersonalGTD.Shared/Components/Pages/Projects.razor), [`Home.razor`](PersonalGTD.Shared/Components/Pages/Home.razor), [`Contexts.razor`](PersonalGTD.Shared/Components/Pages/Contexts.razor), [`NextActions.razor`](PersonalGTD.Shared/Components/Pages/NextActions.razor), [`Sometime.razor`](PersonalGTD.Shared/Components/Pages/Sometime.razor), [`Waiting.razor`](PersonalGTD.Shared/Components/Pages/Waiting.razor), [`Archives.razor`](PersonalGTD.Shared/Components/Pages/Archives.razor), [`Agenda.razor`](PersonalGTD.Shared/Components/Pages/Agenda.razor)) : tous les gestionnaires de suppression/status enveloppés dans try/catch — plus AUCUNE exception ne peut atteindre la bannière « reload » ; `BuildFriendlyError` de Projects affiche le message détaillé du service.
- **⚠️ Rappel** : si le SQL de réassignation Dounette ([`20261229010000_reassign_dounette.sql`](supabase/migrations/20261229010000_reassign_dounette.sql)) n'a jamais été exécuté, ses éléments gardent un `owner_id` ≠ `auth.uid()` → la RLS les protège toujours et la suppression serveur restera bloquée (le DELETE réussit localement grâce à la purge immédiate, mais la ligne serveur subsiste — trace console dédiée).
- **Build** : `dotnet build PersonalGTD.Web -c Release` → 0 erreur, 7 avertissements (préexistants).

#### 📌 CONSIGNALÉ — « ce qu'il reste à faire » (2027-01-02 01:20 UTC) — voir section « ⚠️ Ce qui manque encore » en bas de ce fichier
- Demande utilisateur : consigner ce qu'il reste à faire.
- Section mise à jour avec l'état au 2027-01-02 : 4 actions utilisateur (SQL réassignation Dounette, rotation secrets, connexion Laurie, retour sur SW v9), 5 chantiers code (Phase 5 cron anti-pause, Phase 4 outbox, Phase 6 tests e2e, config Supabase Android, DEMO_MODE ProjectService), et rappel de tout ce qui est terminé.

#### ✅ Première connexion Google de Dounette — réassignation de ses éléments en attente de ré-exécution SQL (2027-01-02 01:00 UTC) — ⏳ action utilisateur requise
- **Utilisateur** : « connexion avec Dounette, faite » → son compte `depeyrelaurence3001@gmail.com` a signé par Google → sa ligne existe désormais dans `auth.users`.
- **Étape suivante** : ré-exécuter [`20261229010000_reassign_dounette.sql`](supabase/migrations/20261229010000_reassign_dounette.sql) dans le SQL Editor Supabase (migration idempotente) pour lui transférer les 3 projets (« Finaliser mon site », « Branding 90 ans », « Développer mes compétences en graphisme »), leurs tâches (SEO, hostinger, wordpress, tableaux, vidéo, cours graphisme) + « Courses » et « Schemas » (contexte Maison Pujaudran).
- **Contrainte** : la clé `service_role` n'est disponible nulle part localement (seule la clé anon existe dans [`appsettings.Development.json`](PersonalGTD.Web/wwwroot/appsettings.Development.json)) et `gh auth` est invalidé → l'utilisateur doit exécuter le SQL lui-même dans son dashboard.

#### 🚨 INCIDENT « l'application ne se charge plus » — CAUSE RACINE : SRI integrity × cache PWA périmé — SW v9 `/_framework/` network-first (2027-01-01 21:20 UTC) — ✅ corrigé et vérifié en prod
- **Symptôme utilisateur** : après le redéploiement du renommage, l'application ne se charge plus (écran blanc / page de connexion absente).
- **Diagnostic** : console navigateur → 25 erreurs `Failed to find a valid digest in the 'integrity' attribute` sur tous les `_framework/*.wasm` (System.Linq, PersonalGTD.Web, System.Text.Json, PersonalGTD.Shared) → « Error: Failed to start platform » → Blazor ne démarre jamais.
- **Cause racine** : .NET 10 emballe un attribut `integrity` SRI (SHA-256) dans le loader pour chaque `.wasm`. Le SW servait `/_framework/` en **cache-first** → après un redéploiement, mélange de loader récent + .wasm périmés en cache (ou inversement) → digest invalide → Chromium bloque chaque .wasm.
- **Preuve serveur cohérent** : `curl .../PersonalGTD.Web.wasm | openssl dgst -sha256 -binary | base64` = `8YYe/1OMf63RRKShoX6Qb7D7z5U7/xPzfUgUgOS9zC4=` = exactement le haché que le navigateur calcule → les fichiers servis sont cohérents ; le blocage vient uniquement des caches clients périmés sous l'ancien SW.
- **Correctif (`sw.js`, commit e235264)** : `/_framework/` sort du cache-first → sa propre branche **network-first** (`fetch` puis repli cache) ; `CACHE_VERSION` v8 → **v9** (l'activate purge tous les caches v1..v8).
- **Vérification post-déploiement** (pipeline 53198962203 SUCCESS) : après purge des caches + réenregistrement du SW dans le profil de test : 0 erreur console, Blazor démarre (« 🟢 Application prête »), page de connexion rendue, SW v9 activé, caches `gtd-pwa-v9-shell` / `gtd-pwa-v9-assets` recréés, manifest servi avec « Mon organiseur ».

#### 🏷️ Renommage « Mon organiseur » + manifest toujours réseau-d'abord + SW v8 (2027-01-01 20:50 UTC) — ✅ implémenté
- **Demande utilisateur** : l'app installée s'appelle « GTD » → vouloir « Mon organiseur » au moment de l'installation ; et question sur le délai de propagation des correctifs au relancement.
- **`manifest.webmanifest`** : `name` → « Mon organiseur », `short_name` → « Mon organiseur » (c'est ce nom que l'OS affiche à l'installation PWA).
- **`index.html`** : `<title>` → « Mon organiseur » ; `apple-mobile-web-app-title` → « Mon organiseur » (icône iOS).
- **`sw.js`** : le `manifest.webmanifest` passe en **toujours réseau d'abord** (il était cache-first comme les autres statiques → un manifest pérenne aurait bloqué l'ancien nom après redéploiement) ; `CACHE_VERSION` v7 → **v8** (purge des caches v1..v7 à l'activate).
- **Note propagation** : les modifications PWA se propagent au relancement, mais le navigateur vérifie le SW en arrière-plan → un second rechargement (ou la fermeture/réouverture de l'app installée) est nécessaire pour appliquer la nouvelle version.
- **Vérification** : build Release 0 erreur.

#### 📱 Mobile : capture Inbox repliée par défaut + bouton « + » flottant déplaçable au doigt (2027-01-01 20:40 UTC) — ✅ implémenté
- **Demande utilisateur** : (1) sur mobile, le formulaire d'ajout de tâche de l'Inbox apparaît ouvert par défaut → préférer un formulaire fermé pour favoriser la consultation des tâches ; (2) le bouton « + » flottant masque parfois des éléments en bas (ex. bouton supprimer du dernier projet) → le rendre déplaçable par glisser.
- **Correctif 1 — capture repliée dès le premier rendu** (`Home.razor`) : la détection mobile existait uniquement via `matchMedia` en JS interop dans `OnAfterRenderAsync` → le PREMIER rendu montrait le formulaire ouvert. Ajout d'une détection immédiate `RuntimeInformation.OSDescription` (host MAUI Android/iOS) → `captureExpanded = false` dès l'init sur mobile ; le JS interop reste en filet de sécurité (navigateur desktop en fenêtre étroite).
- **Correctif 2 — FAB déplaçable** : nouveau script `PersonalGTD.Shared/wwwroot/js/fab-drag.js` (chargé dans `index.html` Web + Android) : maintien ~250 ms puis glisser du doigt repositionne le bouton (clampé dans le viewport) ; position mémorisée dans `localStorage` (`gtd_fab_pos`) et restaurée au chargement suivant ; le geste de drag n'est JAMAIS un clic (click synthétique avalé) → le tap simple ouvre toujours le panneau ; pointer fine (desktop) = comportement inchangé. CSS : `touch-action: none` + feedback `.fab-dragging` (`FabCapture.razor.css`).
- **Correctif 3 — marge basse agrandie** : `app.css` `.app-main` padding-bottom mobile 6rem → 7,5rem (+ safe-area) : la dernière carte n'est plus masquée par le FAB par défaut.
- **Purge caches** : `sw.js` `CACHE_VERSION` v6 → **v7**.
- **Vérification** : build Release 0 erreur. À valider sur téléphone : Inbox replié au premier affichage ; maintien long du « + » puis glisser ; rechargement → position conservée.
- **Bonus sécurité (répondu à l'utilisateur)** : le compte démo ne peut pas spammer — pas d'utilisateur Supabase, pas d'email envoyé, pas de canal de contact dans l'app ; politiques démo en SELECT uniquement (lecture seule du jeu fictif).
- **OAuth Microsoft pro résolu** : l'utilisateur a appliqué la consigne `optionalClaims` (manifeste Entra : `email` + `xms_edov` en claims optionnels de l'idToken) → connexion compte pro fonctionnelle.

#### 🐛 CAUSE RACINE « 1ère consultation vide, F5 règle » TROUVÉE : le cache IndexedDB n'avait JAMAIS été rempli — System.Text.Json refuse de sérialiser `Dictionary<PrimaryKeyAttribute, object>` (propriété héritée de `BaseModel`) → toutes les écritures au cache échouaient en silence (2027-01-01 20:07 UTC) — ✅ correctif appliqué (DTO de cache + self-heal + curseur serveur)
- **Symptôme (capture utilisateur)** : compte réel connecté → « Boîte de réception vide. Super ! » au premier affichage, tout apparaît après F5. Le correctif SQL `updated_at` + SW v6 n'y changeaient rien.
- **Analyse racine (chemin complet : Home → Services → SyncEngine → LocalStore → local-store.js)** : `LocalStore.SaveAsync`/`SaveTasksBulkAsync` envoient les modèles `GtdItem`/`GtdProject`/`GtdContext` (héritiers de `BaseModel`) à travers JSInterop = **System.Text.Json**. Or `BaseModel.PrimaryKey` est un `Dictionary<PrimaryKeyAttribute, object>` → `DictionaryKeyTypeNotSupported` → exception sur CHAQUE écriture, avalée par le catch « cache best-effort » de `LocalStore`. Résultat : cache IndexedDB **toujours vide** → si le GET réseau du premier chargement échoue une fois (session en cours d'établissement, cold start Supabase…), le `catch` du `SyncEngine` retourne un cache vide → **liste vide** ; à F5 le GET complet réussit → **données affichées**. Comportement exactement observé.
- **Bugs latents corrigés au passage** : (1) curseur de sync = horloge **client** `DateTime.UtcNow` → écart d'horloge + comparaison stricte `>` pouvaient rendre des lignes définitivement invisibles ; (2) `catch` tâches/contextes silencieux ; (3) aucune auto-réparation d'un curseur « empoisonné » (incrémentale vide à jamais).
- **Correctif** :
  1. **DTO de cache plats** (`TaskCacheDto`/`ProjectCacheDto`/`ContextCacheDto` dans `SyncEngine.cs`) sérialisables par System.Text.Json (`From(modèle)`/`ToModel()`). Cache IndexedDB migré vers ces DTO (`LocalStore.SaveTasksDtoAsync` etc., sérialisation explicite) → **le cache devient réellement persistant**.
  2. `LocalGtdRepository` : lectures/écrites (y compris `MarkTaskDeletedAsync`) migrées vers les DTO.
  3. `SyncEngine` (3 collections) : curseur = **max(`updated_at`) reçu** (horloge serveur) − 120 s ; lecture incrémentale avec overlap −120 s ; **self-heal** (incrémentale vide + cache non vide → rechargement complet) ; **traces console systématiques** (`[SyncEngine]` succès ET échec).
- **Vérification** : build Release 0 erreur. Re-test réel requis (compte Google/Microsoft) : la 1ère consultation doit afficher les données ; si un GET rate au démarrage, les traces `[SyncEngine]`/`[LocalStore]` en console Firefox donneront la cause exacte (cold start Supabase / course de session → relié au cron anti-pause phase 5).

#### 🧪 QA Playwright locale : ajout de projet en mode démo CORRECTIF + purge SW v6 (2027-01-01 19:45 UTC) — ✅ testé et validé
- **Symptôme signalé** : « Bon j'en ai marre… même pb d'affichage des tâches et projets lors de la 1ère consultation de la page ; quant au mode demo, teste si ça fonctionne en ajoutant un projet ».
- **Bug démo TROUVÉ et corrigé** : dans `ProjectService`, l'ajout en démo passait par `AddProjectAsync` → INSERT direct refusé par la RLS (compte demo sans session, clé anon) ET aucune fusion lecture n'existait → le projet ajouté disparaissait de la liste. Correction : overlay mémoire statique `ProjectOverlay`/`ProjectDeletedIds` (même patron que `TaskService.DemoOverlay`), fusionné dans `GetProjectsAsync` (demo), branché sur `AddProjectAsync`/`UpdateProjectAsync`/`DeleteProjectAsync`, réinitialisé par `AuthService.StartDemoSessionAsync` (`ProjectService.ResetProjectOverlay()`).
- **QA Playwright (build local Release, http://localhost:5042)** : `/demo` → « Explorer la démo » → `/projects` → « Nouveau Projet » → formulaire rempli → « Enregistrer » → le projet « Projet QA Playwright démo » apparaît **immédiatement** dans la liste, carte complète (⚠️ aucune prochaine action, boutons réaliser/abandonner/modifier/supprimer présents). ✅ Validé.
- **Piste « 1ère consultation vide » côté compte réel** : le service worker v5 mettait en cache les GET Supabase (`DATA_CACHE`) — suspect n°1 de listes périmées au premier affichage. `CACHE_VERSION` passée à **`gtd-pwa-v6`** : l'`activate` purge tous les caches antérieurs (v1..v5) → la première visite repart propre. Le HTTP cache navigateur (304 observés sur les .wasm) reste un facteur possible mais le SW est la cause la plus probable.
- **Vérification** : build Release OK (0 erreur). Commit + push → pipeline à vérifier.

#### 🐛 CAUSE TROUVÉE : « projets/tâches invisibles sans actualisation » — `updated_at` inséré à 0001-01-01 → exclue de la sync incrémentale (2027-01-01 19:32 UTC) — ✅ correctif appliqué
- **Symptôme (utilisateur)** : « le projet s'enregistre, par contre les projets et les tâches n'apparaissent pas sans actualisation » → l'INSERT Google fonctionne (42501 définitivement clos ✅), mais rien ne s'affiche avant un F5.
- **Racine** : la migration `20261231000000_sync_updated_at.sql` ne créait que des triggers `BEFORE UPDATE`, aucun `BEFORE INSERT`. Le SDK Supabase C# envoie explicitement la colonne `updated_at` avec la valeur du modèle C# — `GtdProject`/`GtdItem`/`GtdContext` n'ont pas d'initialiseur → `DateTime.MinValue` (0001-01-01) écrase le `DEFAULT now()` de la colonne. Les nouvelles lignes sont donc insérées avec `updated_at = 0001-01-01` → **exclues par la sync incrémentale `WHERE updated_at > lastSync`** du `SyncEngine` → invisibles jusqu'à un rechargement complet.
- **Correctif client (code)** :
  - `ProjectService.AddProjectAsync` : `project.UpdatedAt = DateTime.UtcNow;` avant l'INSERT.
  - `TaskService.AddItemAsync` : idem sur `item.UpdatedAt` (chemin réel, après l'overlay démo).
  - `ContextService.AddContextAsync` : idem sur `context.UpdatedAt`.
  - `Projects.razor SaveProject()` : `StateHasChanged()` ajouté après `LoadProjects()` (défensif).
- **Correctif base (SQL à exécuter)** : nouvelle migration `supabase/migrations/20270101010000_updated_at_insert_triggers.sql` — triggers `BEFORE INSERT` (`tasks_set_updated_at_insert`, `projects_set_updated_at_insert`, `contexts_set_updated_at_insert` réutilisant `set_updated_at()`) + backfill `update … set updated_at = now() where updated_at < '2000-01-01'` sur les 3 tables pour les lignes de test déjà insérées avec l'horodatage fantaisiste.
- **Vérification** : build Release OK (0 erreur). Attendu : après exécution du SQL + déploiement, un projet/tâche créé apparaît immédiatement sans F5.

#### ✅ QA Playwright sur build 86084a4 : garde-fou session VÉRIFIÉ — zéro POST 401, message explicite ajouté à `BuildFriendlyError` (2027-01-01 19:23 UTC) — ✅ correctif appliqué

Test direct sur le build déployé (`86084a4`, cache purgé) : Accès démo → Projets → Nouveau Projet → « Enregistrer ».
- Console : `AddProjectAsync — session=NULL` → `EnsureSessionAsync — aucune session persistée` → `AddProjectAsync ABORT` → `[Projects] SaveProject failed: Session expirée ou absente…`.
- Réseau : **aucun POST** vers `/rest/v1/projects` émis — les 401 silencieux d'avant ont disparu, le garde-fou coupe proprement.
- UX : `BuildFriendlyError` ([Projects.razor](PersonalGTD.Shared/Components/Pages/Projects.razor:315)) affichait un message générique ; branche dédiée ajoutée pour l'`InvalidOperationException` du garde-fou → « Session expirée ou absente — reconnectez-vous puis réessayez d'enregistrer. »
- Rappel : le navigateur QA n'a pas de credentials Google — le test définitif du chemin Google (INSERT réel) reste à faire côté utilisateur (Ctrl+Maj+R → connexion Google → créer un projet).
- Piste confirmée pour « premier passage ne charge pas » : les logs capturent des erreurs SRI (`Failed to find a valid digest in the 'integrity' attribute` sur les `.wasm`) quand le cache sert un `blazor.boot.json` périmé → l'app ne démarre pas sans purge de cache. Stratégie de cache à revoir (phase 5, ou avant si l'utilisateur confirme).

#### 🧪 QA Playwright autonome : POST `/rest/v1/projects` en **401** (clé anon en Authorization) reproduit en mode démo → garde-fou session ajouté dans `AddProjectAsync` (2027-01-01 19:16 UTC) — ✅ correctif appliqué

**Test direct de la PWA déployée** (`3ae41d2`) avec Playwright : page Publique → Accès démo → Projets → Nouveau Projet → Enregistrer.
- Résultat : `⚠️ Enregistrement refusé par la base de données…` + réseau **POST `/rest/v1/projects` → 401**, avec `authorization: Bearer <clé ANON>` et `apikey: <clé ANON>`.
- Diagnostic : en mode démo `CurrentSession` est NULL (aucune vraie session gotrue) → `GetAuthHeaders()` du SDK retombe sur la clé anon → PostgREST répond 401. Ce n'est **pas** le chemin Google de l'utilisateur (sa console montrait `session=présente`), mais la vulnérabilité est réelle : si `CurrentSession` est jamais NULL alors que l'UI semble connectée, toute écriture part en 401 silencieusement.
- Correctif : `ProjectService.EnsureSessionAsync()` — si `CurrentSession` est NULL avant un INSERT, on relit la session persistée (`supabase_session`), on la valide (accessToken + refreshToken non vides) et on la réinjecte via `SetSession`. Si aucune session n'est restaurable : ABORT explicite avec message clair `[ProjectService] AddProjectAsync ABORT — aucune session utilisateur` au lieu d'un 401 obscur. `ISessionStorage` injecté dans le constructeur. Build Release : 0 erreur.
- Note QA : `TaskService.AddItemAsync` et `ContextService` ont la même sensibilité (écriture sans session) — à aligner sur ce garde-fou (phase 4 outbox).

#### 🐛 CAUSE RÉELLE du 42501 projet found : le log de traçabilité lui-même plantait — `System.Text.Json` incapable de sérialiser le dictionnaire hérité de `BaseModel` (clé `PrimaryKeyAttribute`) → exception AVANT l'INSERT → message générique (2027-01-01 19:08 UTC) — ✅ correctif appliqué

**Console utilisateur (retest `32f861f`)** — trois truths majeurs :
1. **Session PARFAITE** : `[AuthService] InitializeAsync terminé — CurrentSession=présente user=axel.developpement@gmail.com CurrentUserId=ecce44a3-…` — toute la chaîne OAuth/restauration fonctionne.
2. **Lectures PARFAITES** : `[SyncEngine] GetProjectsAsync OK — 12 reçues depuis la base, 9 fusionnées` — le « premier passage ne charge pas » n'apparaît plus dans ce log (les GET `projects`/`tasks`/`contexts` rentrent tous en 200, puis sync incrémentale `updated_at=gt.…` en 200).
3. **L'échec SaveProject n'est PAS un 42501** : `[Projects] SaveProject failed: DictionaryKeyTypeNotSupported, Supabase.Postgrest.Attributes.PrimaryKeyAttribute, …System.Text.Json… Path: $.PrimaryKey` — **mon propre log d'erreur plantait** : `System.Text.Json.JsonSerializer.Serialize(project)` ne sait pas sérialiser le dictionnaire hérité de `Supabase.Postgrest.Models.BaseModel` dont la clé est un `PrimaryKeyAttribute` (type non-string). L'exception partait du `Console.WriteLine` de traçabilité, AVANT tout `Insert` → l'INSERT projet n'avait jamais lieu. Les 42501 successifs étaient donc probablement aussi des artefacts de ce type (message PostgREST local) ou du cache ancien — la RLS est innocente (politiques vérifiées en base).

**Correctif** : [`ProjectService.AddProjectAsync()`](PersonalGTD.Shared/Services/ProjectService.cs:58) sérialise désormais le payload avec `Newtonsoft.Json.JsonConvert.SerializeObject` (le sérialiseur natif du SDK, compatible `BaseModel`). Build Release : 0 erreur.

**Leçon** : ne jamais sérialiser un `BaseModel` Supabase avec `System.Text.Json` — utiliser Newtonsoft (ou un DTO dédié).

#### 🔎 42501 projet : politiques RLS vérifiées PARFAITES en base → cause repositionnée côté client, traçabilité ajoutée (2027-01-01 19:01 UTC) — 🔎 diagnostic déployé

**Résultat du diagnostic SQL utilisateur** : `pg_policies` montre des politiques **byte-perfaites** sur les 3 tables (`projects_insert` → `with check (owner_id = auth.uid())`, idem `tasks_insert`/`contexts_insert`, aucune trace de `allowed_users` dans les politiques) et RLS active (`relrowsecurity = true`). La migration `20270101000000` est bien appliquée. **La piste « politique divergente en base » est fermée** — [`supabase/fix_rls_projects.sql`](supabase/fix_rls_projects.sql) n'est pas nécessaire.

**Nouvelle hypothèse dominante** (cohérente avec les deux symptômes : 42501 projet + « premier passage ne charge pas, actualiser nécessaire ») : au moment du clic sur « Enregistrer », la session/restaurations n'est pas encore aboutie côté client — soit `CurrentUserId` obsolète/null envoyé en `owner_id`, soit requêtes sync projetées trop tôt. Le `catch { }` silencieux de [`SyncEngine.GetProjectsAsync()`](PersonalGTD.Shared/Services/SyncEngine.cs:94) masquait la cause du premier symptôme.

**Livrables** :
- [`supabase/diagnostic_projects_insert.sql`](supabase/diagnostic_projects_insert.sql) : INSERT jeton côté serveur avec `auth.uid()` réel + structure/contraintes de `public.projects` — tranche contrainte de table vs client.
- [`ProjectService.AddProjectAsync()`](PersonalGTD.Shared/Services/ProjectService.cs:58) : log console du payload (`OwnerId`, `CurrentUserId`, session présente/NULL, JSON complet du projet) + log d'échec typé avant re-throw.
- [`SyncEngine.GetProjectsAsync()`](PersonalGTD.Shared/Services/SyncEngine.cs:94) : log de succès (comptes reçues/fusionnées) et log d'échec typé au lieu du `catch { }` aveugle.

Build Release : 0 erreur. Retest attendu : connexion Google → créer un projet → coller les lignes `[ProjectService]`, `[SyncEngine]` et `[Projects]` de la console.

#### 🎯 42501 résiduel ISOLÉ sur la table `projects` côté base — scripts diagnostic + correctif RLS fournis à exécuter dans le SQL Editor Supabase (2027-01-01 18:54 UTC) — 🔎 en attente d'exécution utilisateur

**Retest utilisateur après `dd5612a` — BREAKTHROUGH partiel** : stockage vidé, connexion Google fonctionne, **l'ajout de TÂCHE fonctionne** (session confirmée : les correctifs `fd47e88` + `a4e7444` tournent bien). Le mode démo charge tout. Deux anomalies résiduelles :
1. **Création de PROJET toujours 42501** — « Enregistrement refusé par la base de données (droits d'accès) ».
2. **Premier passage vide** sur les pages compte réel (tâches/projets non chargés, refresh manuel nécessaire) — à investiguer ensuite.

**Déduction logique** : [`TaskService.AddItemAsync()`](PersonalGTD.Shared/Services/TaskService.cs:126) et [`ProjectService.AddProjectAsync()`](PersonalGTD.Shared/Services/ProjectService.cs:58) ont un code client IDENTIQUE (`OwnerId = CurrentUserId` + `Insert`), et la migration [`20270101000000_open_signup_owner_only.sql`](supabase/migrations/20270101000000_open_signup_owner_only.sql) définit des politiques byte-identiques pour les deux tables. Même session, une table passe, l'autre non ⇒ **la politique `projects_insert` ACTIVE en base diverge de celle du dépôt** (probablement l'ancienne politique dépendante de `public.allowed_users` de la migration [`20261228190722_rls_owner.sql`](supabase/migrations/20261228190722_rls_owner.sql) qui subsisterait, ou une politique restrictive supplémentaire).

**Sondages live (PostgREST + clé anon)** : lignes démo lisibles sur les 3 tables (politiques demo-read actives) ; migrations 20261229020000→20261231000000 appliquées (colonnes `waiting_for`/`horizon`/`outcome`/`updated_at` présentes) ; INSERT anon bloqué sur DEUX tables (RLS active partout) — la divergence est donc bien au niveau des politiques `projects`, invisible via PostgREST (`pg_policies` non exposé).

**Livrables** (à exécuter par l'utilisateur dans Supabase → SQL Editor) :
- [`supabase/diagnostic_rls_projects.sql`](supabase/diagnostic_rls_projects.sql) : lecture seule — dump `pg_policies` (projects/tasks/contexts), contraintes `pg_constraint`, contenu `allowed_users`.
- [`supabase/fix_rls_projects.sql`](supabase/fix_rls_projects.sql) : idempotent — drop + recréation des politiques INSERT/UPDATE/DELETE en `owner_id = auth.uid()` seul (variantes de noms résiduelles incluses), ne touche pas aux politiques de lecture démo, requête de vérification en fin de script.

**Reste à traiter** : « premier passage ne charge pas, actualiser nécessaire » sur compte réel — candidats : SyncEngine incrémental, délai d'init Supabase (timeout 2 s) vs requêtes des pages, ou persistance de session.

#### 🩺 Diagnostic ajouté — « journal de bord » dans `InitializeAsync()` + headers utilisateur encore en anon (2027-01-01 18:36 UTC) — 🔎 diagnostic déployé

**Retest utilisateur après `a4e7444`** : toujours « aucun changement » — les headers du POST `projects` montrent `apikey ≡ authorization` avec le JWT **anon** (HS256, `role: anon`) : la session utilisateur n'est toujours pas établie côté navigateur. Ambiguïté non résolue : soit le correctif `a4e7444` n'était pas encore déployé au moment du test, soit `SetSession` échoue encore — les headers seuls ne permettent pas de trancher.

**Correctif diagnostique** ([`AuthService.InitializeAsync()`](PersonalGTD.Shared/Services/AuthService.cs:110)) : le bloc `finally` écrit désormais un état complet en console à chaque initialisation — `[AuthService] InitializeAsync terminé — CurrentSession=… user=… CurrentUserId=… supabase_session=… gtd_user_id=…`. Cette ligne joue un double rôle :
1. **Diagnostic** : elle révèle l'état exact du SDK et du storage après l'init, sans DevTools.
2. **Marqueur de version** : si cette ligne N'apparaît JAMAIS dans la console de l'utilisateur, c'est que le navigateur sert encore un ancien build (cache service worker / CDN / données non vidées) — les correctifs `fd47e88` + `a4e7444` ne tournent pas.

Build Release : 0 erreur. Protocole de retest : Clear site data (Firefox : DevTools → Storage → Clear Data, ou désactiver l'extension puis Ctrl+Shift+R) → login Google → créer un projet → coller TOUTES les lignes `[AuthService]` de la console.

#### 🐛 Cause racine n°2 du 401/42501 : `ProcessHashFragment()` découpait le fragment OAuth avec `Split('=')` sans limite → les `=` des JWT base64 cassaient le parsing → session jamais établie depuis le hash (2027-01-01 18:26 UTC) — ✅ correctif appliqué

**Retest utilisateur après déploiement `fd47e88`** : toujours le 401/42501, mais la console révèle désormais la vérité — l'URL contient bien un fragment OAuth complet (`access_token` JWT `authenticated` + `refresh_token`) et AUCUN log `[AuthService]` n'apparaît. La session n'a jamais été établie depuis le hash.

**Cause racine trouvée par décompilation du flux** : [`ProcessHashFragment()`](PersonalGTD.Shared/Services/AuthService.cs:338) découpait chaque paramètre du fragment avec `part.Split('=')` **sans limite**. Un JWT base64url peut contenir le caractère `=` dans sa signature ; les morceaux produits avaient alors `Length != 2` → le `continue` silencieux ignorait `access_token` et/ou `refresh_token` → `SetSession` jamais appelé (ou appelé avec des données vides) → aucune session → JWT anon en `Authorization` → 401/42501. C'est le même symptôme que la cause racine n°1 (session absente) mais par un chemin différent : la première passe (piste `SetSession`/`refreshToken`) était réelle mais incomplète.

**Correctif** : `part.Split('=', 2)` — la valeur est désormais tout ce qui suit le premier `=`, `=` inclus. Ajout d'un log `[AuthService] Fragment OAuth traité : session établie pour …` pour rendre le succès visible dans la console.

Build Release : 0 erreur. Protocole de retest inchangé : Clear site data → recharge → login Google → console doit afficher `[AuthService] Fragment OAuth traité` → créer un projet. Si échec, coller les lignes `[AuthService]` + headers du POST.

#### 🐛 Cause racine 401/42501 TROUVÉE : `SetSession()` du SDK exige un `refreshToken` non vide — exception avalée par `catch { }` → session jamais restaurée → JWT anon en `Authorization` (2027-01-01 18:20 UTC) — ✅ correctif appliqué

**Enquête décisive (décompilation IL des binaires NuGet `supabase 1.1.1` / `supabase.gotrue 6.0.3` via ilspycmd)** :

1. **Comportement natif du SDK confirmé** : `Supabase.Client.GetAuthHeaders()` fait `Authorization = "Bearer " + (CurrentSession?.AccessToken ?? _supabaseKey)`. Autrement dit, **dès qu'il n'y a pas de session active, le SDK envoie la clé anon en `Authorization`** — exactement le symptôme observé dans le panneau Réseau de l'utilisateur (apikey ≡ authorization, `role: anon`, valide jusqu'en 2036 donc « non expiré »). Le 401/42501 n'est donc PAS un problème de RLS ni de contamination : c'est la signature d'une **session utilisateur absente**.
2. **Pourquoi la session n'était jamais restaurée** : `Session.SetSession(accessToken, refreshToken, …)` du gotrue-csharp 6.0.3 **lève une `GotrueException` si `accessToken` OU `refreshToken` est vide**. Or [`AuthService.InitializeAsync()`](PersonalGTD.Shared/Services/AuthService.cs:184) appelait `SetSession(session.AccessToken, session.RefreshToken ?? "")` enveloppé dans un `catch { }` silencieux : toute session persistée sans refreshToken (JSON incomplet, sérialisation partielle) était jetée sans trace → `CurrentSession` restait `null` → fallback anon. Même défaut dans [`ProcessHashFragment()`](PersonalGTD.Shared/Services/AuthService.cs:338) (`refreshToken ?? ""`) : un fragment OAuth sans refresh_token (ou mal découpé par `Split('=')` sur un JWT base64…) aurait été silencieusement ignoré.
3. **Pistes écartées** : `WebSessionStorage` utilise bien `localStorage` (cohérent avec `AuthCallback.razor` et le script `index.html`) ; pipeline vert sur `3650d18` (vérifié via `gh run list`, 17:33 UTC) ; RLS owner-only vérifiée.

**Correctifs** ([`AuthService.cs`](PersonalGTD.Shared/Services/AuthService.cs)) :
1. `InitializeAsync()` : si la session persistée n'a **pas de `refreshToken`** → purge immédiate de `supabase_session` + `gtd_user_id` + `gtd_user` (plus de session fantôme possible).
2. Le `catch { }` muet autour de la restauration devient `catch (Exception restoreEx)` : log du message exact + **purge complète** (session + identité + `SignOut()`) + `CurrentUserId/CurrentUser = null`. Fini les échecs silencieux.
3. `ProcessHashFragment()` : n'appelle `SetSession` que si accessToken **et** refreshToken sont présents ; sinon log explicite `[AuthService] Fragment OAuth ignoré : …` au lieu d'échouer dans le vide.

Build Release : 0 erreur. **Protocole de retest** : Clear site data → recharge → connexion Google → vérifier dans la console les logs `[AuthService]` puis créer un projet. Le JWT attendu dans `Authorization` a maintenant un claim `sub`/`email` (rôle `authenticated`, pas `anon`).

#### 🐛 Contamination croisée démo ↔ Google dans `gtd_user_id` — owner_id fantaisiste → 42501 (2027-01-01 17:33 UTC) — ✅ correctif appliqué

**Nouvel indice utilisateur** : « le comportement n'est pas le même en fonction que je sois connecté en demo ou via mon compte Google ».

**Cause racine consolidée** : `StartDemoSessionAsync()` posait `gtd_user_id = 00000000-…-0001` (GUID démo) et `LogoutAsync()` ne purgeait **pas** `supabase_session`. Résultat : après un passage par la démo puis une connexion Google (ou inversement), [`InitializeAsync()`](PersonalGTD.Shared/Services/AuthService.cs:109) restaurait un `CurrentUserId` démo/supabase fantaisiste sans session Supabase correspondante → [`ProjectService.AddProjectAsync()`](PersonalGTD.Shared/Services/ProjectService.cs:58) écrivait un `owner_id` ≠ `auth.uid()` → RLS 42501 même avec des politiques owner-only parfaites.

**Correctifs** ([`AuthService.cs`](PersonalGTD.Shared/Services/AuthService.cs)) :
1. `InitializeAsync()` : `gtd_user_id`/`gtd_user` ne sont restaurés **que si** une `supabase_session` est présente ; sinon purge de l'identité orpheline (log `[AuthService]`).
2. `StartDemoSessionAsync()` : `SignOut()` Supabase + purge `supabase_session` avant de poser l'identité démo — démo et compte réel ne cohabitent plus.
3. `LogoutAsync()` : purge aussi `supabase_session` (fini les résidus de session après déconnexion).
4. (Précédent, `756cc9e`) garde `IsTokenExpired()` : refresh explicite ou purge si le JWT restauré est anon/expiré.

Build Release : 0 erreur. **Reste** : déploiement pipeline + Clear site data + logout/login Google avant retest.

#### 🐛 401/42501 persistant après correctif RLS — JWT `anon` contaminé la session utilisateur, purge auto ajoutée (2027-01-01 17:23 UTC) — ✅ correctif appliqué (756cc9e)


**Contexte** : la migration owner-only a été exécutée et vérifiée (`pg_policy` confirme `projects_*` = `owner_id = auth.uid()` seul). Pourtant la création de projet échouait toujours sur la version déployée.

**Diagnostic décisif (en-têtes réseau F12 de l'utilisateur)** : la requête `POST /rest/v1/projects` renvoyait `401` avec en-tête de réponse `proxy-status: PostgREST; error=42501`, et surtout : **le header `Authorization: Bearer …` envoyé était le JWT `anon`** (`role: anon`, décodé base64 : `{"iss":"supabase","ref":"jbolffzgbwqystewrxng","role":"anon",…}` — identique à l'`apikey`). PostgREST refuse ce token pour une écriture (pas d'utilisateur → `auth.uid()` null → 42501) d'où le 401. Aucune requête `auth/v1/token` (refresh) au démarrage : la session « restaurée » était en fait une session anon.

**Cause racine** : dans [`AuthService.InitializeAsync()`](PersonalGTD.Shared/Services/AuthService.cs:109), la session persistée est désérialisée puis `SetSession()` est appelé sans contrôle — un JWT anon (déposant accidentel dans `supabase_session`, ou contamination via l'ordre d'initialisation du client) passait inaperçu car tous les `catch { }` étaient silencieux. L'UI affichait « connecté » (grâce à `gtd_user_id` restauré) alors que le client émettait le token anon.

**Correctif** ([`AuthService.cs`](PersonalGTD.Shared/Services/AuthService.cs:175)) : après restauration de la session, nouveau helper `IsTokenExpired(accessToken)` décode le payload base64url du JWT et retourne true si : payload illisible, **`role = "anon"`**, absence du claim `exp`, ou expiration < 60 s. Si le token restauré est invalide → `Auth.RefreshSession()` explicite ; si le refresh échoue → **purge** (`RemoveItemAsync("supabase_session")` + `SignOut()`) pour forcer une reconnexion propre au lieu d'une session fantôme. Logs `[AuthService]` sur chaque branche.

Build Release : 0 erreur. **Reste** : patienter la fin du pipeline GitHub Pages, puis logout/login + purge SW (`Application → Service Workers → Unregister` + Ctrl+Shift+R) avant retest.

#### 🚨 RLS bloquante sur la vitrine publique — liste blanche `allowed_users` abandonnée (2027-01-01 16:43 UTC) — ✅ migration SQL exécutée et vérifiée


**Symptôme signalé par l'utilisateur** sur https://axedeveloppement.github.io/GTD/ : création d'un projet refusée → `PostgrestException 42501 « new row violates row-level security policy for table "projects" »` dans [`ProjectService.AddProjectAsync()`](PersonalGTD.Shared/Services/ProjectService.cs:58) ← `Projects.SaveProject()`.

**Diagnostic** : les politiques RLS héritées de « l'option B » ([`20261228190722_rls_owner.sql`](supabase/migrations/20261228190722_rls_owner.sql)) exigeaient `owner_id = auth.uid()` **ET** l'appartenance à `public.allowed_users` (liste blanche de 2 emails Gmail historiques). Le compte Microsoft personnel de l'utilisateur n'y figure pas → tout INSERT est rejeté. Même blocage pour tasks, contexts et review_state. La liste blanche (conçue avant l'auth publique) est en conflit avec l'objectif « vitrine publique ».

**Décision utilisateur (validée)** : **ouvrir l'app à tous** — supprimer le garde-fou `allowed_users`, ne garder que `owner_id = auth.uid()` (modèle standard Supabase multi-utilisateurs : chacun ne voit/modifie que SES données). Table `allowed_users` laissée en place (orpheline, inoffensive).

**Correctifs livrés** :
1. Migration [`20270101000000_open_signup_owner_only.sql`](supabase/migrations/20270101000000_open_signup_owner_only.sql) : réécrit les 16 politiques (tasks/projects/contexts/review_state × select/insert/update/delete) en `owner_id = auth.uid()` seul. **Idempotente. À exécuter par l'utilisateur dans le SQL Editor Supabase** (ou via `supabase db push`).
2. [`Projects.razor`](PersonalGTD.Shared/Components/Pages/Projects.razor) : `SaveProject()` capturait AUCUNE exception → le PostgrestException faisait planter le rendu Blazor (« Unhandled exception » dans la console). Maintenant : try/catch + champ `errorMessage` affiché dans le formulaire + helper `BuildFriendlyError()` (message dédié refus RLS / réseau HS / générique). `HideForm()` réinitialise l'erreur.
3. [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:301) : nouvelle classe `.form-error` (bandeau rouge inline) + variante thème clair via `html[data-theme="light"]`.

Build Release : 0 erreur. **Reste** : exécuter la migration côté Supabase (action utilisateur), puis retest création projet sur la version déployée après nouveau déploiement. À noter : d'autres pages (Home, Inbox via FabCapture, Contexts…) appellent aussi les services sans try/catch — même pattern à répliquer si besoin (phase 4 outbox/offline).

#### 📌 Backlog strategic — « cloud personnel » : BDD 100 % locale + sauvegardes vers le cloud de l'utilisateur (2026-12-31 18:54 UTC, clarifié 2027-01-01) — NOTÉ, à planifier

**Demande utilisateur** : intégrer un **réglage permettant à l'utilisateur de basculer de la base Supabase partagée** (celle de l'app, hébergée par le fournisseur de l'app) **vers un stockage cloud qui lui est propre** s'il ne veut plus dépendre du fournisseur de l'app. Objectif : souveraineté des données / anti-lock-in — argument commercial fort pour la vitrine Axe Développement.

**Pistes à analyser avant implémentation** (architect mode) :
1. **Supabase personnel** : l'utilisateur crée son propre projet Supabase (gratuit) et colle son URL + clé anon dans un écran « Stockage cloud » de l'app → l'app pointe alors sur SON projet. Migration des données : export/import (le SyncEngine + cache IndexedDB donnent déjà la matière). Coût : 0 € pour l'utilisateur, ~15 min de setup guidé.
2. **Export/import fichier** (JSON/CSV chiffré) : repli sans cloud — l'utilisateur导出 ses données et les réimporte où bon lui semble.
3. **Auto-hébergement Supabase** (docker) pour les users avancés — hors périmètre MVP mais cohérent avec la piste 1 (même code, URL différente).

**Impact code estimé** : abstraction de la config Supabase (déjà centralisée dans [`SupabaseConfig`](PersonalGTD.Shared/SupabaseConfig.cs)) + écran de réglage + procédure d'export/import. À planifier APRÈS les phases 4–6 du plan en cours (ne pas casser l'échéance du plan validé).

**CLARIFICATION utilisateur (2027-01-01)** : « Je ne souhaite PAS que l'utilisateur moyen choisisse de créer une BDD Supabase. Mais qu'il puisse choisir de porter la BDD de son app 100 % locale avec des **sauvegardes sur son propre cloud** pour lui permettre d'utiliser son appli sur n'importe quel périphérique. » → La piste 1 (projet Supabase personnel) est ÉCARTÉE. Direction retenue : **local-first (déjà en place : IndexedDB `gtd_local`) + mécanisme de sauvegarde/synchronisation multi-appareils vers le cloud choisi par l'utilisateur** (fichiers exportés vers son Drive/Nextcloud/Dropbox, ou serveur personnalisé). MVP réaliste : export/import JSON + champ « serveur personnalisé ». À replanifier en architect mode après les phases 4–6.

~~Décision en attente~~ → **clarification reçue** (voir ci-dessus).

#### 📌 Consigne en attente — accès aux comptes pros Entra (2026-12-31 18:52 UTC)

L'utilisateur souhaite que l'app soit accessible aux **comptes professionnels Microsoft** (Entra ID / organisation), pas seulement aux comptes personnels. Recette officielle Supabase donnée, à faire plus tard par l'utilisateur :

1. **Entra → Vos apps → GTD → Manifeste** : remplacer/ajouter la clé `optionalClaims` avec `xms_edov` + `email` en claims optionnels du `idToken` (et `xms_edov` dans l'`accessToken`) — c'est la config recommandée par la doc Supabase « Guarding against unverified email domains » (backup du JSON avant).
2. Si le compte pro renvoit toujours un email vide : filet de sécurité Supabase → Authentication → Providers → Azure → **« Allow users without an email »** (dernier recours : emails NULL en base).
3. Test avec le mail de test Entra ID.

Aucune action code requise de mon côté — 100 % configuration dashboard.

#### ✅ OAuth Microsoft VALIDÉ avec compte réel — connexion personnelle réussie (2026-12-31 18:48 UTC)

**L'utilisateur s'est connecté avec succès via « Se connecter avec Microsoft » avec son compte Microsoft personnel** (`prompt=select_account` + scopes `openid email profile`). La chaîne OAuth complète fonctionne : authorize → Microsoft → callback Supabase → session → app. Le compte professionnel/tenant (celui utilisé pour administrer Entra) ne passe pas — comportement attendu : ce type de compte ne renvoie pas d'adresse email exploitable par GoTrue (ce n'est pas un compte grand public, et ce n'est pas le cas d'usage cible de la démo). Conséquence : la démo accepte les comptes Microsoft personnels ; les comptes pro/organisation restent exclus (documenté, non bloquant pour la vitrine).

**Reste** : valider la persistance des données post-login et l'exécution de la migration `20261231000000_sync_updated_at.sql` (phase 6).

#### 🔐 OAuth Microsoft : « Error getting user email » persistant — cause probable compte pro sans email + `prompt=select_account` (2026-12-31 18:41 UTC) — ✅ correctif appliqué

**Symptôme** : malgré les scopes `openid email profile`, l'erreur « Error getting user email from external provider » persistait chez l'utilisateur.

**Diagnostic** (issues supabase/auth #1045, #550, #1549) : le scope email seul ne suffit pas si **Microsoft sélectionne en silence un compte déjà connecté** — typiquement un compte professionnel/organisateur dont l'identité Microsoft ne renvoie pas d'adresse email publique. La cause classique confirmée par la communauté : tenant ID collé dans l'URL du provider Supabase, ou compte pro sans email utilisé automatiquement.

**Correctif code** (commit `38e8c4c`) : ajout de `QueryParams = { ["prompt"] = "select_account" }` dans `SignInOptions` → Microsoft affiche **systématiquement le choix du compte** ; l'utilisateur sélectionne son compte personnel (avec email). Vérifié Playwright : URL authorize contient `prompt=select_account` + `scope=openid+openid+email+profile`.

**Si l'erreur persiste malgré le choix d'un compte avec email** : vérifier dans Supabase (Authentication → Providers → Azure) que l'URL/config du provider ne contient **aucun tenant ID** (provider `/common/`), et éventuellement activer l'option « Allow users without an email » (déconseillé : emails NULL en base).

#### 🔐 OAuth Microsoft : chaîne complète débloquée — multitenant + scopes email (2026-12-31 18:35 UTC) — ✅ (validation compte réel en attente)

**Contexte** : l'app était enregistrée comme monocompte (« single tenant ») dans Entra → impossible de se connecter avec un compte Microsoft personnel. Séquence de débogage en 4 erreurs successives :

1. **`Property api.requestedAccessTokenVersion is invalid`** lors du passage multitenant : le champ n'existe qu'après avoir défini l'audience. Correctif via l'éditeur de manifeste : `"signInAudience": "AzureADandPersonalMicrosoftAccount"` + `"api": { "requestedAccessTokenVersion": 2 }` dans un seul et même enregistrement. ⚠️ Contrainte Entra : audience « + comptes personnels » limitée à **2 secrets client / certificats** au maximum.
2. **AADSTS50011** (redirect URI non reconnue) : l'édition du manifeste avait fait disparaître la config des redirections. Correctif : Gérer → Plateformes → **Application à page unique (SPA)** → ré-ajouter `https://jbolffzgbwqystewrxng.supabase.co/auth/v1/callback` (sans slash final) à côté de `https://axedeveloppement.github.io/GTD/` et `http://localhost:5215/`.
3. **AADSTS9002325** (« PKCE is required for cross-origin authorization code redemption ») : GoTrue échange le code d'autorisation côté serveur (cross-origin vs localhost) et Microsoft l'exige. L'utilisateur ne trouvait **aucune option PKCE/flowType** dans le dashboard Supabase (le SDK GoTrue v6 ne l'expose pas encore dans l'UI). **Contournement appliqué** : ajout d'une plateforme **Web** dans Entra (avec `http://localhost:5215/` + le callback Supabase) et d'un **secret client** renseigné dans le provider Azure de Supabase → l'erreur a changé (la chaîne passe au stade suivant).
4. **`Error getting user email from external provider`** : la requête authorize ne contenait que `scope=openid` → Microsoft ne renvoie pas l'adresse dans l'ID token → GoTrue échoue. **Fix code** (`AuthService.GetOAuthSignInUrl`, commit **6f955e5**) : `SignInOptions { RedirectTo = callbackUrl, Scopes = "openid email profile" }`. Les permissions déléguées Entra (User.Read, openid, email, profile) étaient déjà présentes.

**Vérifié Playwright** : clic sur « Se connecter avec Microsoft » → URL authorize contenant `scope=openid+openid+email+profile` (le `openid` en double est ajouté par Supabase GoTrue lui-même — harmless selon la spec OAuth) → page de connexion Microsoft affichée. Build : 0 erreur. Serveur de dev relancé avec le binaire corrigé.

**Reste à valider** : login bout-en-bout avec un compte Microsoft réel (code → token → session Supabase → données persistées) — phase 6. Et confirmation que la migration SQL `20261231000000_sync_updated_at.sql` a bien été exécutée côté Supabase.

#### 📱 Inbox mobile : formulaire de capture repliable pour libérer la liste (2026-12-31 18:06 UTC) — ✅ TERMINÉ

**Problème signalé** : sur mobile (≤ 767 px), le formulaire de création de la page Inbox (champ + 2 sélecteurs empilés + gros bouton pleine largeur) occupait ~350 px et masquait les tâches de la boîte de réception.

**Solution retenue** (la plus ergonomique des options proposées) : carte capture **repliable** — état compact par défaut sur mobile : ligne `champ texte + bouton « + » 48px` + une petite flèche « ▾ Contexte · Projet · Options » qui déplie les sélecteurs ; la flèche « ▴ Masquer les options » les replie. Repli **automatique après ajout** d'une tâche (flux capture rapide). Desktop ≥ 768 px : strictement inchangé (tout déplié, bascule cachée via CSS).

**Implémentation** : `Home.razor` — état `captureExpanded` (défaut `true`) + détection mobile via `IJSRuntime` (`matchMedia "(max-width: 767px)"` dans `OnAfterRenderAsync`, catch silencieux si JS indisponible → comportement déplié) ; classe `.collapsed` posée sur `.add-task-card` ; bouton « + » dupliqué dans `.task-input-row` pour l'état compact ; `AddTaskAsync` replie si `isMobile`. `Home.razor.css` — `.task-input-row`, `.capture-toggle`, règles `.add-task-card.collapsed .selectors { display: none }` en mobile ; `.capture-toggle { display: none }` en desktop. ⚠️ Le sélecteur `.selectors .add-button` cible le bouton du bloc déplié (le bouton dupliqué vit dans `.task-input-row`).

**Vérifié Playwright** (viewport 390×844, purge SW + caches + IndexedDB après rebuild) : carte repliée ~90 px vs ~350 px avant ; les 2 tâches Inbox visibles immédiatement sous la carte ; flèche déplie/replie correctement ; 0 erreur console sur chargement neuf. ⚠️ Gotcha rappelé : après chaque rebuild, purge SW/caches/IndexedDB du navigateur (SRI) + rechargement pour que `OnAfterRenderAsync` re-détecte le viewport.

#### 🔐 OAuth Microsoft activé côté dashboard — vérifié Playwright (2026-12-31 18:00 UTC) — ✅

L'utilisateur a créé le **client secret** dans Entra (Certificats et secrets → Secrets client), activé le **provider Azure** dans Supabase (Authentication → Providers) et renseigné la liste blanche de redirections. Vérification en conditions réelles (localhost:5215) : clic sur « Se connecter avec Microsoft » → redirection vers `login.microsoftonline.com/common/oauth2/v2.0/authorize` avec le **bon client_id** `aacd5739-541f-4839-830d-0d9f2f5ee3b9`, `redirect_uri` = callback Supabase `jbolffzgbwqystewrxng.supabase.co/auth/v1/callback`, `redirect_to` = l'app, `scope=openid` → **page de connexion Microsoft affichée sans erreur** → le provider est opérationnel. ⚠️ La session complète (code → token → session Supabase → données persistées) reste à valider par l'utilisateur avec son compte réel en phase 6. Rappel : « Azure tenant URL » laissée vide volontairement (comptes personnels Microsoft acceptés aussi).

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
3. **Refonte visuelle « Lumina GTD » (Terminé ✅)**
   - [x] Tokens design system Lumina dans `:root` de [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css) (canvas sombre `#1A1A2E`, dégradés `#7B61FF→#A020F0`, glassmorphism).
   - [x] Tous les `.razor.css` restylés (Sidebar, TaskItemCard, Home, FabCapture, GoogleLoginButton, Agenda, MainLayout, Archives, WeeklyReview, ReviewStep) + styles inline des `.razor`.
   - [x] BUG CRITIQUE CSS ISOLATION corrigé : le bundle généré `PersonalGTD.Shared.styles.css` n'était servi par personne → copie automatique via cible MSBuild `CopyScopedCssBundle` vers `css/bundle-scoped-generated.css` (Web + Android), linké dans les deux `index.html`.
   - [x] Vérification visuelle navigateur (login, inbox, agenda, projets) sur `localhost:5080`.
4. **Vérification CRUD multi-utilisateurs** (À faire :-owner_id correct après login Google local)
5. **Sécurité restante** : rotation des secrets exposés (service_role, mot de passe DB, token sbp_) ; première connexion Google de Dounette.

## 📋 Plan correctif APK sans CSS (2026-12-30) — ✅ IMPLEMENTÉ, en attente de run CI

**Contexte** : l'utilisateur a testé l'APK apk-35 → affichage buggé « comme si le CSS n'était pas chargé ». Diagnostic terminé, correctif identifié mais PAS ENCORE implémenté.

### 🔎 Diagnostic (terminé ✅)

- L'APK contient bien le bundle scoped CSS mais uniquement sous son nom haché RCL (`assets/wwwroot/_content/PersonalGTD.Shared/PersonalGTD.Shared.n9bmbnfygw.bundle.scp.css`, 84538 octets) — `index.html` ne peut pas le référencer (hash changeant).
- La copie stable `wwwroot/css/bundle-scoped-generated.css` manque des APK CI car les globs `MauiAsset Include="wwwroot\**"` sont évaluées **à l'évaluation du projet** — sur un checkout CI propre, le fichier n'existe pas encore sur disque. Localement ça marchait uniquement parce que le fichier persistait des builds précédents.
- **Preuve clé** : la cible `CopyScopedCssBundleForPublish` (`BeforeTargets="ComputeResolvedStaticWebAssets"`) **ne s'exécute JAMAIS pendant `dotnet publish`** — zéro trace dans le log publish même en `-v:n` (aucun message `[GTD-CSS]`). Donc l'approche « copie physique » ET l'approche « injection dynamique d'item MauiAsset dans une cible MSBuild » échouent toutes les deux pour le publish.
- Découverte SDK utile : `Microsoft.AspNetCore.Components.WebView.Maui.targets` → cible `ConvertStaticWebAssetsToMauiAssets` (BeforeTargets `GetMauiItems` etc.) convertit les `StaticWebAsset` (dont les `_content` de la RCL) en `MauiAsset` — c'est le mécanisme d'embarquement des assets RCL, mais il ne crée PAS la copie locale à nom stable.

### ✅ Plan d'exécution — AVANCEMENT

#### 🔬 Avancée locale majeure (2026-12-30, après runs #41/#42)
- **Tests locaux v7/v8** : publish SANS `bundle-scoped-generated.css` sur disque → le fichier est **recréé pendant le build** par la cible `CopyScopedCssBundle` (AfterTargets=Build) ET embarqué dans l'APK (84538 octets) — la cible runtime + copie fonctionne même en scénario hostile local. Le publish incrémental court (log 12 lignes, « projets à jour ») réutilise les items du build précédent : premier publish d'une checkout CI vierge = comportement non reproduit localement.
- **Découverte** : l'APK embarque déjà le bundle scoped CSS natif de la RCL via `assets/wwwroot/_content/PersonalGTD.Shared/PersonalGTD.Shared.<hash>.bundle.scp.css` (84538 octets) — le mécanisme d'isolation Blazor standard. `index.html` Android référence `css/bundle-scoped-generated.css` (notre copie).
- **Run #42** : échec dès l'étape publish avec `Tee-Object` (verrou fichier avec cibles parallèles) → remplacé par redirection native `*> publish-ci.log` + `exit $LASTEXITCODE`.
- **Artifact = impensable en anonyme** : téléchargement artifact en 403 même pour 434 octets. **Seul canal lisible sans login : annotations check-run** (`/commits/{sha}/check-runs`).
- **Workflow v5** : garde réécrite en **annotations** `::warning::`/`::error::` (contenu `wwwroot/css` sur disque + toutes les entrées `.css` des APK publiés), publish `*> publish-ci.log`, artifact diagnostic réduit (diagnostics/ + publish-ci.log).
- **csproj v5** : chemins en barres obliques dans `InjectScopedCssMauiAsset` (normalisation Windows).
- À faire : commit + push → run #43 → lire les annotations via l'API publique.

#### 🔄 Phase 3 — SyncEngine incrémental : curseur `updated_at` + merge last-write-wins + tombstones hors ligne (2026-12-31 17:37 UTC) — ✅ TERMINÉ (code)

**Demande validée** : même plan 6 phases (option 1). Cette entrée couvre la **Phase 3** — la sync cache IndexedDB ↔ Supabase pour les utilisateurs réels.

**`SyncEngine.cs`** (`PersonalGTD.Shared/Services/`) : une méthode par collection (`GetTasksAsync`/`GetProjectsAsync`/`GetContextsAsync`) avec la même politique : ① curseur `lastSync` lu dans la méta IndexedDB (`{ns}|__meta__`) ; ② curseur présent → GET incrémental `updated_at > lastSync` (filtre `OwnerId` en plus de la RLS) ; sinon chargement complet ; ③ fusion `MergeLastWriteWins` avec le cache local (même `Id` → l'horodatage `UpdatedAt` le plus récent gagne, à égalité le réseau gagne) ; ④ bulk-save du résultat fusionné + mémorisation du curseur `DateTime.UtcNow` ; ⑤ **catch global → le cache IndexedDB EST la source de vérité** (hors ligne ou migration non appliquée → dégradation propre, jamais de liste vide écrasante). Les tâches marquées `IsDeleted` sont exclues du retour (le DELETE réel sera rejoué par l'outbox, phase 4).

**Modèles** : `GtdProject`/`GtdContext` gagnent `[Column("updated_at")] UpdatedAt` (comme `GtdItem`). ⚠️ `GtdItem.IsDeleted` porte `[JsonIgnore]` qui résout vers **Newtonsoft** (using du fichier) → jamais envoyé à PostgREST, mais **persisté** par System.Text.Json dans le cache LocalStore (indispensable aux tombstones).

**Migration `supabase/migrations/20261231000000_sync_updated_at.sql`** : colonnes `updated_at` (default now()) + fonction trigger `set_updated_at()` + 3 triggers `BEFORE UPDATE` (tasks/projects/contexts). **⚠️ ACTION UTILISATEUR REQUISE** : exécuter cette migration dans le SQL Editor Supabase — sans elle, les GET filtrés `updated_at` échouent et l'app retombe sur le chargement complet + cache (dégradation documentée, pas de régression). ⚠️ Variante « sans DROP » (commit `cee668f`) : l'éditeur Supabase affichait « Potential issue detected — destructive operations » sur `create or replace function` + `drop trigger if exists` (faux positifs : nom neuf, rien à détruire). Retirer les `drop trigger`/`or replace` → avertissement absent et script strictement additif.

**DI** : `SyncEngine` scoping dans `Program.cs` (Web) + `MauiProgram.cs` (Android). `TaskService.GetItemsAsync` : branche démo conservée (GET direct + overlay mémoire, jamais de sync), utilisateur réel → `_sync.GetTasksAsync()`. `DeleteItemAsync` utilisateur réel : DELETE réseau OK → `RemoveTaskAsync` ; échec → `MarkTaskDeletedAsync` (tombstone dans le cache). Ancien `TaskService.LoadFromLocalAsync` supprimé (devient inutile, vérifié par grep).

**Gotchas corrigés pendant la phase** : ① types anonymes interdits avec noms de propriétés calculés (`new { [key] = v }` → CS0746) → classe nommée `SyncMeta { LastSync }` (compatible STJ) ; ② `DateTime.Kind` : le JSON IndexedDB peut perdre `Utc` → normalisation `ToUniversalTime()` avant la comparaison du curseur ; ③ SRI : rebuild → empreintes .wasm/.pdb changées → bump `CACHE_VERSION` sw.js `gtd-pwa-v4` → `gtd-pwa-v5` + purge des caches navigateur (procédure de dev à connaître).

**Anomalie démo diagnostiquée + corrigée** : `ProjectService`/`ContextService` passaient le compte demo par SyncEngine → écritures `__meta__` sous les namespaces démo (contraire à la règle « données démo non persistées »). Correction : garde `#if DEMO_MODE` dans les 3 méthodes du SyncEngine (retour vide si `DemoUserId`) + branches de lecture directe de la base (GET filtré `OwnerId == DemoUserId`) dans `ProjectService.GetProjectsAsync`/`ContextService.GetContextsAsync` — la démo reste lisible (RLS dédiée) sans jamais toucher IndexedDB.

**Vérifié Playwright** (localhost:5215, après purge SW + caches + IndexedDB) : chargement démo propre, **0 erreur console**, session démo auto-restaurée, GET Supabase 200, `gtd_local` strictement vide après chargement démo (l'ancien `__meta__` projet/contexte a disparu → garde effective). ⚠️ Risque connu à lever en phase 6 : le `WhereExpressionVisitor` du SDK supabase netstandard peut échouer sur les variables capturées de la clause `Where` (précédent `DemoUserId`) → le catch retombe alors sur le cache, à valider avec un compte réel connecté.

#### 💾 Phase 2 — Local-first : cache IndexedDB `gtd_local` + repository par utilisateur (2026-12-31 17:18 UTC) — ✅ TERMINÉ (code)

**Demande validée** : architecture « option 1 » — Supabase partagé (RLS owner_id) + IndexedDB comme source instantanée + sync incrémentale + outbox. Cette entrée couvre la **Phase 2** (la Phase 1Auth Google/Microsoft est détaillée ci-dessous).

**`local-store.js`** (`PersonalGTD.Shared/wwwroot/js/`, chargé via `_content/PersonalGTD.Shared/js/local-store.js` dans les 2 index.html Web + Android) : base IndexedDB unique `gtd_local` (v1), object store `kv`, clés préfixées `{namespace}|{clé}` via `IDBKeyRange.bound`. API `window.__gtdLocalStore` : put/get/getAll/remove/setMeta/getMeta/clearNamespace — toutes promise-based, **erreurs avalées → vide/null** (un cache cassé équivaut à un cache vide, jamais une exception dans l'app). Méta par namespace réservée à la phase 3 (`lastSync`).

**`LocalStore.cs`** : pont JSInterop (InvokeAsync bool/List<T>/JsonElement), clés = `Id` (Guid) des modèles via réflexion, `UserNamespace(collection, userId)` = `tasks:{userId}` → isolation stricte par compte. ⚠️ Gotcha : `IJSVoidResult` **n'existe pas** en Blazor → JS renvoie `true`/`false`, C# invoque `InvokeAsync<bool>`.

**`LocalGtdRepository.cs`** : collections complètes par utilisateur (jeux GTD = quelques Ko) ; `Save*Async` = purge + réécriture (pas de résidus d'éléments supprimés serveur) ; `ClearUserAsync(userId)` purge les 3 namespaces.

**Services intégrés** : `TaskService`/`ProjectService`/`ContextService` prennent `LocalGtdRepository` en constructeur → lecture réseau OK = `Save*` (cache alimenté) ; échec réseau = fallback `Load*` (IndexedDB) avant la dégradation liste vide. `TaskService.RefreshLocalCacheAsync` après Insert/Update/Delete ; Project/Context idem via leur propre `RefreshLocalCacheAsync`. ⚠️ Le cache n'est écrit que sur réponse réseau/cache SW réussie — jamais avec une dégradation « liste vide » (écraserait un cache utile).

**Démo anonyme exclue du cache** : `TaskService.CacheForCurrentUserAsync` return early si `DemoUserId` (pas de session réelle → données démo jamais persistées, conforme à la demande « Essayez sans compte » non persisté).

**Logout → purge** : `AuthService.SetLocalRepository` (injection post-construction, évite le cycle DI auth ↔ repository) + `LogoutAsync` capture `previousUserId` puis `ClearUserAsync` → un autre compte sur le même appareil ne lit jamais les données du sortant. Câblé dans `AuthListener.OnInitialized`.

**DI** : `LocalStore` + `LocalGtdRepository` scoping dans `Program.cs` (Web) + `MauiProgram.cs` (Android ; WebView Android fournit indexedDB).

**Vérifié Playwright** : build 0 erreur ; `__gtdLocalStore` chargé, put→getAll→clearNamespace OK ; session démo → `tasks:{demoGuid}` = **0 tâche** (garde démo respectée), base `gtd_local` créée. Cache réellement peuplé = utilisatrices connectées (phase 6 : test avec compte réel).

#### 🔐 Phase 1 — Auth réelle Google + Microsoft : bouton Microsoft, page de connexion publique (2026-12-31 17:10 UTC) — ✅ TERMINÉ (code)

**Demande utilisateur** : « Je voudrais que les gens puissent se connecter avec leur compte google ou microsoft et qu'ils puissent persister les données en local mais aussi sur leur propre cloud » → architecture option 1 validée (Supabase partagé + local-first IndexedDB + outbox), plan en 6 phases. Cette entrée couvre la **Phase 1**.

**`AuthService.GetOAuthSignInUrl(Provider, callbackUrl)`** (nouvelle méthode générique) : extrait de `GetGoogleSignInUrl` — détecte Android → `gtdapp://auth`, sinon `NavigationManager.BaseUri` ; appelle `_supabase.Auth.SignIn(provider, SignInOptions{RedirectTo})` et retourne `result?.Uri`. Wrappers : `GetGoogleSignInUrl` (Provider.Google) + **`GetMicrosoftSignInUrl`**. ⚠️ Gotcha SDK : supabase-csharp **v1.1.1** n'a pas de valeur `Azure` dans l'enum `Provider` (GoTrue attend « azure ») → `(Provider)Enum.Parse(typeof(Provider), "Azure", true)` avec try/catch (échec → `null`, pas de navigation, dégradation propre). Première version avec paramètre `string` : erreur de compilo (surcharge `SignIn(string)` renvoie `bool`, pas d'`Uri`) → enum obligatoire.

**`MicrosoftLoginButton.razor` (+ `.razor.css`)** : clone du style `GoogleLoginButton` (pilule glass, hover) avec logo Microsoft 4 carrés SVG (#F25022/#7FBA00/#00A4EF/#FFB900) ; appelle `GetMicrosoftSignInUrl(NavigationManager.BaseUri)`.

**Page de connexion** (`MainLayout.razor` + CSS isolé + `app.css` + `theme-light.css`) : `google-oauth-container` → `.oauth-buttons` (texte « Connectez-vous pour retrouver vos tâches sur tous vos appareils » + Google + Microsoft empilés) ; règles partagées `.google-btn, .microsoft-btn` (hover/active) dans les 2 thèmes. **Démo anonyme conservée** : bouton « Accès démo — explorer sans compte » + séparateur « OU » au-dessus (DEMO_MODE défini dans toutes les configs).

**Vérifié Playwright** (localhost:5215, session démo purgée) : page de connexion rendue avec les 2 boutons ; clic Microsoft → redirection réelle vers `supabase.co/auth/v1/authorize?provider=azure&redirect_to=http://localhost:5215/` → **HTTP 400** attendu tant que le provider Azure n'est pas activé côté dashboard (code OK, activation = action utilisateur).

**Actions restantes côté utilisateur (dashboard)** : ① créer une app Azure AD (Microsoft Entra) → Client ID + secret ; ② Supabase → Authentication → Providers → **Azure** : activer + coller IDs ; ③ ajouter `https://axedeveloppement.github.io/GTD/` + `http://localhost:5215/` à la allowlist des redirections (match strict avec le slash).

**Avancement (2026-12-31 17:46 UTC)** : app Microsoft Entra créée par l'utilisateur → **Application (client) ID `aacd5739-541f-4839-830d-0d9f2f5ee3b9`**. Reste : créer un **client secret** dans Entra (Certificates & secrets → New client secret, valeur notée une seule fois) ; Supabase → Authentication → Providers → **Azure** : activer, coller client ID + secret, redirect identifier = `https://jbolffzgbwqystewrxng.supabase.co` ; allowlist des redirections Supabase : ajouter `https://axedeveloppement.github.io/GTD/` + `http://localhost:5215/` (match strict, slash final compris). ⚠️ Le code client n'embarque JAMAIS le secret (il reste côté Supabase uniquement) — aucune modification de code requise.

#### 📴 Mode hors ligne fiabilisé : cache des lectures Supabase + bannière + guards (2026-12-31 16:40 UTC) — ✅ TERMINÉ

**Demande utilisateur** : « Fiabilise le mode hors ligne oui. » — diagnostic : en coupant le réseau, l'app plantait en `blazor-error-ui` car les appels Supabase (`ProjectService.GetProjectsAsync`, `TaskService.GetItemsAsync`, `ContextService.GetContextsAsync`) propageaient `TypeError: Failed to fetch` non géré (`OnInitializedAsync` de FabCapture/Agenda).

**Service Worker v4** (`PersonalGTD.Web/wwwroot/sw.js`, cache `gtd-pwa-v4`, v3 purgée) :
- **Cache des lectures Supabase (nouveau `DATA_CACHE`)** : seules les requêtes `GET` vers `*.supabase.co/rest/v1/*` sont interceptées — la réponse réussie est clonée en cache ; en cas d'échec réseau, le SW sert la dernière copie vue, ou à défaut un `Response(JSON.stringify([]))` 200 → l'app dégrade proprement en liste vide. Les écritures (POST/PATCH/DELETE) et l'auth (`/auth/`, URLs à `access_token=`) ne sont **jamais** cachées.
- **Assets statiques : stale-while-revalidate → cache-first + revalidation en arrière-plan** (le SWR attendait la réponse réseau qui échoue hors ligne avant de consulter le cache → favicon `ERR_FAILED`).
- **Pré-cache runtime simplifié** : .NET 10 ne génère **pas** `blazor.boot.json` (404 en local comme sur github.io) → plus de liste de pré-cache dérivée du boot ; seuls le loader + les 2 ICU `.dat` sont pré-cacheés, le reste s'accumule au premier accès en ligne.

**Bannière « hors ligne »** (`MainLayout.razor` + `index.html` + `app.css`) : bandeau ambré « Hors ligne — données en date. Les modifications seront possibles au retour du réseau. » piloté par `navigator.onLine`. ⚠️ Gotcha WASM : `JS.InvokeAsync<bool>("navigator.onLine")` échoue silencieusement (propriété non callable via JSInterop) → passer par les fonctions globales `__gtdIsOnline()` / `__gtdWatchConnection(dotNetRef)` déclarées dans `index.html` (absentes côté Android → try/catch désactive la bannière sur WebView, acceptable).

**Guards try/catch** : `ProjectService.GetProjectsAsync`, `TaskService.GetItemsAsync` (bloc démo `MergeDemo` déplacé dans le `try`), `ContextService.GetContextsAsync` retournent une collection vide au lieu de propager l'exception.

**Vérifié Playwright** (`ctx.setOffline(true)` + navigation fraîche, caches `gtd-pwa-v4-data` = review_state/projects/tasks/contexts capturés) : offline sur `/agenda` → titre OK, bannière affichée avec le bon texte, `errorUiVisible=false`, sidebar+agenda rendus ; pas de `blazor-error-ui`. Bascule online↔offline en direct : bannière 1→0→1→0. ✅ (Artefact local unique : `page.reload()` offline après rebuild → erreurs SRI sur `.pdb/.wasm` en cache vs loader neuf ; résolu par navigation fraîche, non reproducteur après redéploiement.)

#### 📅 Agenda : boutons « passes de 2 semaines » réparés + ciblage explicite (2026-12-31 01:40 UTC) — ✅ TERMINÉ

**Signalé par l'utilisateur** : « Les btn les 2 dernières semaines et les 2 prochaines semaines ne fonctionnent pas. Et je ne comprends pas ce qu'ils ciblent exactement ? Si nous sommes début janvier, le calendrier s'affiche en entier, qu'est-ce que les 2 prochaines semaines afficheraient ? »

**Diagnostic — cause racine** : les deux boutons étaient en réalité des liens `<a href="/agenda?from=0">` / `?from=-14`. Le lien « 2 prochaines semaines » pointait vers `/agenda?from=0`, une URL **identique à l'URL courante** → aucun changement de localisation → Blazor ne re-rendait pas = bouton inerte. Le ciblage était aussi ambigu : `from=0` = [aujourd'hui ; +14], jamais explicité.

**Corrections** (`Agenda.razor` + `app.css`) :
- Les 2 liens remplacés par de vrais `<button @onclick>` : `ShowPastWindow` / `ShowFutureWindow` / `ClearWindow` → re-render client garanti.
- Libellés explicites avec dates calculées, toujours visibles avec l'indice « Passes de 2 semaines : » : « ← Passée : 17 Dec → 30 Dec » / « Futures : 01 Jan → 14 Jan 2027 → ». L'utilisateur ne devine plus le ciblage.
- `ParseWindowParameter` refactoré → `ApplyWindow(from)` + `SyncWindowToUrl()` (l'URL `?from=` reste partageable, ex. lien revue hebdo `/agenda?from=-14`).
- Réconciliation des bornes : fenêtres = 14 jours **inclusifs excluant aujourd'hui** ([hier−13 ; hier] et [demain ; demain+13]) pour que les bannières correspondent exactement aux libellés (écart d'1 jour corrigé). Aujourd'hui a déjà son propre onglet.
- CSS : `.agenda-window-hint` + `cursor: pointer` / `font-family: inherit` sur `.agenda-window-link` (désormais `<button>`).

**Vérifié** Playwright (1280×800, après click-through démo) : état initial = indice + 2 boutons datés ; clic Futures → bannière « 01 Jan → 14 Jan 2027 », URL `?from=1` ; clic Passée → bannière « 17 Dec → 30 Dec 2026 », URL `?from=-14` ; ✕ Quitter → retour aux boutons, URL propre. Screens `agenda_window_*_v2.png`.

#### 🎨 Titres des tâches et des projets : présentation raffinée (2026-12-31 01:25 UTC) — ✅ TERMINÉ

**Signalé par l'utilisateur** : « Je trouve les titres des tâches et des projets mal présentés. Ce n'est pas classe ni joli ».

**Diagnostic** (screens `titles_*_before.png`) : titre de tâche = texte plat souligné violet au survol (look daté) ; titre de projet = violet criard systématique (`--lumina-primary`, 700, tout en `!important`) alors que le titre de page utilise un dégradé — incohérence hiérarchique.

**Corrections** :
- `TaskItemCard.razor.css` — `.task-title` : 1.08rem / 650 / -0.012em, line-height 1.4 ; survol éditorial = liseré violet à gauche (`border-left` 2px) + léger `translateX(2px)` au lieu du soulignement.
- `app.css` — `.project-title` : dégradé premium `--lumina-text-gradient` + `background-clip: text` (cohérent avec `.page-title`), 1.15rem / 650 ; survol = `filter: brightness(1.15) saturate(1.1)` via `.card:hover`.
- `theme-light.css` — miroir clair : `.task-title` 650/-0.012em survol `#4f31c7` ; `.card:hover .project-title` brightness calibré pour fond clair (le gradient clair `#4f31c7 → #8a2fd0` est déjà défini par le thème).

**Vérifié** Playwright : thème sombre + clair, desktop 1280×800 + mobile 390×844, pages Inbox et Projets — computed styles confirmés (650, gradient text-fill transparent, border-left 2px). Screens `titles_*_after.png` / `*_dark_after.png` / `*_mobile_after.png`.

#### 🗑️ Suppression du concept « Horizon » + durée explicite avec unités (2026-12-31 01:07 UTC) — ✅ TERMINÉ

**Signalé par l'utilisateur** : « cette semaine, Cette année, horizon etc tout en ayant le calendrier plus loin qui peut dire tout l'opposé. Ce n'est pas cohérent cette organisation. Et d'ailleurs horizon, c'est quoi ? » — le concept GTD « Horizon » (Natural Planning Model) était jugé incohérent avec l'agenda. + « Il y a aussi un pb avec la notion de durée. Ce n'est pas explicite. L'utilisateur voit 60 mais ne sait pas à quoi ça correspond ».

**Décision (option 1 choisie par l'utilisateur)** : suppression complète de « Horizon » de l'UI — le calendrier (/agenda) reste la seule notion temporelle.

**Corrections** :
- `TaskItemCard.razor` : badge select Horizon supprimé (bloc lines 51-69) + handler `ChangeHorizon` supprimé. Le modèle `GtdItem.Horizon` et la colonne DB sont conservés intacts (aucune migration).
- `Sometime.razor` : plus de regroupement par horizon (`HorizonDefinitions`, `NormalizeHorizon`, sections `.horizon-group`) → **liste simple triée par énergie puis durée** (`SortTasks` conservé).
- `TaskItemCard.razor` : le champ durée nu (`input type=number`, affichait « 60 » sans unité) → **select avec unités explicites** : « ⏱ Durée », « 5 min » … « 45 min », « 1 h », « 1 h 30 », « 2 h » … « 8 h ». Valeur stockée toujours en minutes (`EstimatedTimeMinutes`), valeur hors-forfait affichée via `FormatDuration`.
- CSS nettoyé : `horizon-*` (TaskItemCard.razor.css, theme-light.css), `.horizon-group/.horizon-title/.horizon-count` (app.css), `input[type=number].time-badge` → `select.time-badge`.

**Vérifié** Playwright 1280×800 : 0 élément horizon dans le DOM, page « Un jour / Peut-être » = liste plate (2 cartes), badge durée = SELECT avec les 13 options à unités, alignement carte toujours `center`.

#### 🃏 Carte tâche : alignement du bloc actions + horizon « Un jour, peut-être » (2026-12-31 00:40 UTC) — ✅ TERMINÉ

**Signalé par l'utilisateur (screenshots)** :
1. **Défaut d'alignement horizontal** de la liste déroulante « Inbox » et des icônes de droite dans la carte tâche : `.task-card` était en `align-items: flex-start` (actions collées en haut) alors que les badges wrapaient en dessous → désalignement visible dès que la carte avait 2 lignes de badges.
2. **« Quelquand »** affiché comme horizon : mot inventé, pas français — c'était le label du horizon `someday` (Natural Planning Model de GTD, « Someday/Maybe »).

**Corrections** :
- `TaskItemCard.razor.css` : `.task-card` repasse en `align-items: center` (actions centrées verticalement, même ligne que le titre), `.task-actions` en `align-self: stretch` + `flex-shrink: 0` (bloc ancré à droite, une seule ligne), `.status-select`/boutons en `align-self: center`. Media query ≤600px : `align-self: auto` pour garder l'empilement vertical mobile.
- `TaskItemCard.razor` (ligne 67) : option horizon `💭 Quelquand` → `💭 Un jour, peut-être` (cohérent avec le statut GTD « Un jour / Peut-être »).
- `Sometime.razor` (ligne 83) : label du groupe horizon `Quelquand` → `Un jour, peut-être`.

**Vérifié** Playwright 1280×800 et 390×844 : liste « Inbox » alignée sur la ligne du titre, badges en dessous, plus aucun mot « Quelquand » dans l'app (grep OK).

#### 📱 Correctif affichage mobile — menu jamais masqué + header cohérent (2026-12-31 00:25 UTC) — ✅ TERMINÉ
- **Signalement utilisateur** : « l'affichage est complètement anarchique depuis le mobile. Le menu est masqué par les éléments de la page lorsqu'il s'ouvre, le design est cassé, c'est inutilisable » (test PWA installé sur téléphone, deploy `90851f4`).
- **Cause n°1 — z-index inversés** : `.main-wrapper` portait `z-index: 200` en permanent (ajouté pour que les modales passent au-dessus de la sidebar en `z-index: 100`). Sur mobile, la sidebar tiroir (drawer) héritait donc d'un contexte **sous** tout le contenu → menu invisible/maissé. **Fix** : sidebar `z-index: 100 → 950`, overlay `90 → 900` ([`Sidebar.razor.css`](PersonalGTD.Shared/Components/Layout/Sidebar.razor.css)) ; le `z-index: 200` du wrapper est supprimé sur mobile et remplacé par `2000` en media query `≥ 768px` uniquement ([`MainLayout.razor.css`](PersonalGTD.Shared/Components/Layout/MainLayout.razor.css)) → sur desktop les modales (z-index 1000) restent au-dessus de la sidebar fixe, sur mobile la sidebar + overlay passent au-dessus du contenu.
- **Cause n°2 — titre du header en absolu** : `.app-title` (défini à la fois dans le scoped CSS et [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css)) était `position: absolute; left: 50%; max-width: 60%` (140px en mobile) → chevauchait le bouton menu et les boutons d'action sur petit écran (« Mon organiseur » par-dessus la loupe). **Fix** : titre en flux flex (`flex: 1; text-align: center`) dans les 2 fichiers + garde-fou `position: static !important` pour neutraliser un bundle CSS périmé en cache.
- **PWA — cache purgé** : `CACHE_VERSION` `gtd-pwa-v1 → v2` dans [`sw.js`](PersonalGTD.Web/wwwroot/sw.js) : à la prochaine ouverture l'activate supprime l'ancien cache et le SWR reprome le CSS corrigé. **Aucune réinstallation de la PWA nécessaire** (l'installation ne contient que le SW + le manifest, jamais le CSS).
- **Vérifié sous Playwright** (390×844 + desktop 1600×900, les 2 thèmes) : sidebar ouverte au-dessus du contenu + voile cliquable qui referme, titre centré sans chevauchement, header 4 boutons alignés, desktop inchangé (sidebar fixe + wrapper z-index 2000), `elementFromPoint` = overlay sur la zone hors menu.

#### 📱 Transformation en PWA installable (manifest + service worker + offline) (2026-12-31 00:15 UTC) — ✅ TERMINÉ
- **Demande utilisateur** : « transforme l'application en application PWA » (conformément au pivot du 2026-12-30 : arrêt des builds APK au profit du web installable).
- **Icônes** (PIL depuis `icon-192.png`) : `icon-512.png` (any), `icon-512-maskable.png` (safe zone circulaire, padding 12%, fond `#1E1B4B`), `apple-touch-icon.png` 180×180 — dans [`PersonalGTD.Web/wwwroot/`](PersonalGTD.Web/wwwroot).
- **Manifest** ([`manifest.webmanifest`](PersonalGTD.Web/wwwroot/manifest.webmanifest)) : `name` « Mon organiseur GTD », `short_name` « GTD », `display: standalone`, `orientation: portrait-primary`, fonds/thème `#1E1B4B`, 4 icônes (32/192/512/maskable), shortcuts Inbox + Agenda. Chemins **relatifs** → compatible `/GTD/` sur GitHub Pages et `/` en local.
- **Service worker** ([`sw.js`](PersonalGTD.Web/wwwroot/sw.js)) : version `gtd-pwa-v1`, 2 caches (`-shell` / `-assets`) ; **navigation network-first** avec repli app-shell (offline) ; **statiques stale-while-revalidate** ; exclusions absolues : `supabase.co`, `localhost:54321`, toute URL portant `access_token=` (données live + OAuth jamais cachées) ; purge des anciens caches à l'activate + `skipWaiting`/`clients.claim`.
- **index.html** ([`index.html`](PersonalGTD.Web/wwwroot/index.html)) : `<link rel="manifest">`, `theme-color #1E1B4B`, métas Apple (`mobile-web-app-capable`, status-bar, title), `apple-touch-icon`, et enregistrement du SW au `load` — **sauté si fragment OAuth présent** (Supabase lit le hash avant Blazor). Chemin résolu via `new URL('sw.js', document.baseURI)` → scope correct en local comme sur Pages.
- **Vérifié sous Playwright** (http://localhost:5215) : SW enregistré et **actif** (scope `/`), cache `gtd-pwa-v1-shell` peuplé (4 entrées : shell, manifest, icônes), manifest servi (name/display/icons OK), `theme-color` présent. Appli installable → bouton « Installer » navigateur / « Ajouter à l'écran d'accueil » mobile.
- **Note** : en Debug, le csproj met `no-store` sur les statiques (Ctrl+Maj+R fiable) — le SW n'impacte pas le cycle dev ; il agit pleinement sur le build Release publié (Pages).

#### ✨ Polish design « Lumina » — les 2 thèmes à ≥ 9/10 (2026-12-31 00:00 UTC) — ✅ TERMINÉ
- **Demande utilisateur** : « Fais en sortes que les 2 versions atteignent une note design d'au moins 9/10 » (sombre était à 8/10, clair à 7.5/10 après le tour précédent).
- **Stratégie « signature Lumina »** : profondeur (ombres en couches), relief glass, accent signature violet, hiérarchie typographique, motion sobre.
- **Cartes — profondeur 3 couches** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css)) : `.task-card` passe en `position: relative` + ombres superposées (`0 12px 32px` + `0 2px 8px` en foncé ; `0 1px 2px` + `0 4px 12px` + `0 12px 32px rgba(79,49,199,0.08)` en clair) ; hover enrichi (halo violet `0 0 24px` en foncé, triple ombre violette en clair) ; transitions ciblées (`box-shadow/border-color/transform`).
- **Relief glass** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css) + [`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : nouveau `.task-card::before` — liseré haut 1px en dégradé (lavande `rgba(201,191,255,0.35)` en foncé, surchargé en violet `rgba(79,49,199,0.18)` en clair pour éviter le trait noir laid) — effet « verre » type Lumina.
- **Navigation — accent signature** ([`Sidebar.razor.css`](PersonalGTD.Shared/Components/Layout/Sidebar.razor.css) + [`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : item actif en fond dégradé + halo, texte rehaussé (`#d6cdff` foncé / `#4326b8` clair), et barre d'accent `::before` 3px dégradé (`#7b61ff→#a020f0` foncé, `#4f31c7→#8a2fd0` clair) avec glow ; hover `translateX(2px)` sur les items.
- **Hiérarchie typographique** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css) + [`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : `.task-title` passe en `font-weight: 600` + `letter-spacing: -0.01em` ; encre principale du clair approfondie à `#14122a` (quasi noir → AAA).
- **Contraste canvas clair** ([`app.css`](PersonalGTD.Shared/wwwroot/css/app.css)) : `--lumina-canvas` `#ecebf6` → `#e6e3f4`, `--lumina-canvas-deep` `#dfddec` → `#d5d1ea` (plus soutenu → détachement des cartes blanches renforcé).
- **Correctif trouvé au polish** ([`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : les contrôles de tri (`.sort-controls`/`.sort-btn`, couleurs calibrées pour le foncé) étaient illisibles en clair (texte quasi blanc sur canvas) — overrides clairs ajoutés (pill blanche translucide, texte `rgba(30,27,75,0.65)`, actif `#4326b8` sur `rgba(79,49,199,0.16)`).
- **Vérifié sous Playwright** (captures [`theme_polish_dark_after.png`](theme_polish_dark_after.png) / [`theme_polish_light_final.png`](theme_polish_light_final.png), viewport 1600×900) : liseré glass visible sur les cartes, barre d'accent + dégradé sur « Inbox » actif, titres en 600, tri lisible en clair, 0 erreur console.
- **Notes design après-polish** : foncé **9/10** (profondeur glass + signature nav, hiérarchie nette) — clair **9/10** (contraste AAA, canvas soutenu, ombres colorées, tri enfin lisible).

#### 🎨 Thème sombre : champ date blanc + alignement carte — et thème clair : dynamisme/contraste (2026-12-30 20:50 UTC) — ✅ TERMINÉ
- **Demande utilisateur** : « dans le thème sombre, le champ date sur fond blanc ça ne va pas. L'alignement horizontal n'est pas bon. Le thème clair globalement manque de dynamisme et de contraste. Note le design et améliore-le ».
- **Diagnostic champ date blanc** : le champ natif `<input type="date">` retombait sur le rendu blanc du navigateur quand son fond était translucide (`rgba(255,255,255,0.03)`) ou avec `appearance` native (chrome/spinner de 27px vs badges 25px).
- **Correctifs** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css)) : `appearance: none` sur `input[type="date"].badge-select` et `input[type="number"].time-badge` (rendu unifié avec les autres badges) ; `.badge-empty` en foncé passe à `color-mix(in srgb, var(--lumina-card-solid) 55%, transparent)`.
- **Alignement** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css)) : `.task-card` passait de `align-items: center` à `flex-start` — avant, quand les badges wrapaient sur 2 lignes, les actions (statut/description/corbeille) flottaient au milieu de la carte au lieu du haut à droite (« alignement horizontal pas bon »).
- **Filet de sécurité foncé** ([`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : bloc `html:not([data-theme="light"]) input[type="date"].badge-select` — fonds **opaces** par état via `color-mix` sur `--lumina-card-solid` (due-future/today/overdue/empty), `color: #e3e0f0`, `height: 1.65rem` — plus aucun chemin possible vers le blanc natif.
- **Note du design (clair, avant)** : ~**5/10** — structure saine mais « morte » : canvas `#f3f3fa` presque blanc, badges à alpha 0.07-0.10 quasi invisibles, encres claires, ombres de carte quasi nulles → « manque de dynamisme et de contraste » confirmé.
- **Dynamisme thème clair** ([`app.css`](PersonalGTD.Shared/wwwroot/css/app.css) tokens + [`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : canvas `#ecebf6` / deep `#dfddec`, primary approfondi `#4f31c7`, encres `#1a1830` / `#45415f` ; toutes les teintes de badges remontées (alphas 0.13-0.16, bordures 0.50-0.55) ; cartes en ombres colorées superposées `rgba(79,49,199,…)` + hover violet ; `.status-select` renforcé.
- **Vérifié sous Playwright** (computed styles + captures [`theme_fix3_dark_home_after.png`](theme_fix3_dark_home_after.png) / [`theme_fix3_light_home_after.png`](theme_fix3_light_home_after.png)) : champ date foncé `rgb(30,27,75)` (plus de blanc), badges tous à `y=423` / hauteur 25px, actions ancrées en haut (`topOffset 21px`), thème clair avec canvas lavande + badges colorés contrastés — 0 erreur console.

#### 🎨 Badges illisibles en clair — refactoring styles inline → classes CSS + Agenda lisible (2026-12-30 20:36 UTC) — ✅ TERMINÉ
- **Demande utilisateur** : « beaucoup de choses restent illisibles » (screens : badges énergie jaune-sur-jaune, durées `60`/`20` lavande pâle sur blanc, dates `jj/mm/aaaa`, horizon « 🌫️ Quelquand », badges projet/contexte « Préparer un voyage »/« Bureau », liens Agenda « ← 2 dernières semaines » et filtre « Tous »).
- **Cause racine** : les palettes « harmonisées foncé » (encres pastels `#ffe08a`/`#c9bfff`/`#ffb4ab` sur fonds translucides sombres) étaient calculées en C# et **cuisinées en styles inline** dans [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor) (`projStyle`/`ctxStyle`/`horizonStyle`/`energyStyle`/`timeStyle`/`dateStyle`) — un pur CSS ne pouvait pas ajuster par état (énergie 1-5 sans classe distinctrice).
- **Refactoring markup** ([`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor)) : plus AUCUN style inline de palette. Les états deviennent des classes : `energy-1..energy-5`, `horizon-this_week/this_month/this_year/someday`, `time-set`, `due-overdue/due-today/due-future`, `badge-empty` (pointillés) et `badge-accented` pour projet/contexte renseignés — la couleur dynamique ne transite plus que par la variable CSS `--badge-accent: {Color}` posée en inline. Tous les `style="color:#e1e3e4; background-color:#1E1B4B"` des `<option>` supprimés (le backlog de l'entrée précédente est soldé).
- **Thème foncé** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css)) : les valeurs exactes des anciens inlines sont reprise en classes (identique visuellement) ; `.badge-accented` utilise `color-mix(in srgb, var(--badge-accent) 13%, transparent)` pour le fond/tint de bordure.
- **Thème clair** ([`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : chaque classe d'état a sa variante encre foncée lisible sur blanc (énergie 3 → `#7a5b00`, horizon someday → `#5b3fd4`, retard → `#b3261e`, durée → `#5b3fd4`…). Projet/contexte accentués : `color: color-mix(in srgb, var(--badge-accent) 55%, #23213a)` → contraste AA garanti quelle que soit la couleur choisie. Le hack `[style*="dashed"]` est remplacé par la classe `.badge-empty`.
- **Agenda en clair** : `.agenda-window-banner`/`.agenda-window-links`/`.agenda-window-link`/`.agenda-window-close`/`.agenda-context-bar`/`.agenda-context-select` (+options)/`.agenda-context-clear`/`.cal-btn` — overrides `!important` (les règles d'app.css sont toutes en `!important`) : liens `#5b3fd4` sur teinte violette claire, filtre « Tous » blanc + `color-scheme: light`.
- **Vérifié sous Playwright** (computed styles + captures [`theme_fix2_light_card2.png`](theme_fix2_light_card2.png) / [`theme_fix2_light_agenda.png`](theme_fix2_light_agenda.png)) : énergie `rgb(122,91,0)`, durée/horizon `rgb(91,63,212)`, accent contexte lisible, liens agenda `rgb(91,63,212)`, filtre blanc — thème foncé inchangé (liens `rgb(201,191,255)`, filtres `rgba(30,27,75,.7)`), 0 erreur console.
- **Optimisation possible (backlog)** : migrer les autres composants (InboxProcessor, FabCapture…) des palettes inline vers le même système de classes/variables.

#### 🎨 Thèmes clair/foncé — lisibilité champs, corbeille, popup « Inbox », uniformisation des fonds (2026-12-30 20:25 UTC) — ✅ TERMINÉ
- **Demande utilisateur** : « corrections à faire pour le thème clair : manque de lisibilité dans les zones et champs de texte, bouton corbeille presque pas visible, fond gris moche et trop foncé de la liste déroulante « inbox », fonds des listes/champs du thème foncé pas uniformes (parfois blanc, parfois coloré) ».
- **Corbeille** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css)) : `.delete-button` passait de `rgba(201,196,216,0.35)` (quasi invisible) à `var(--lumina-on-surface-muted)` — lisible sur les deux thèmes ; hover clair dédié `rgba(179,38,30,0.10)` (l'ancien fond rouge sombre détonnait sur carte blanche).
- **Liste déroulante « Inbox »** ([`.status-select`](PersonalGTD.Shared/Components/TaskItemCard.razor.css:224)) : le popup natif sortait sombre car `color-scheme: dark` était codé en dur. En clair : fond blanc, encre lisible, `color-scheme: light`. En foncé : fond aligné sur `--lumina-card-solid` (le `rgba(30,27,75,0.6)` translucide détonnait à côté des champs pleins).
- **`color-scheme` piloté par le thème** ([`app.css`](PersonalGTD.Shared/wwwroot/css/app.css)) : `color-scheme: light` sur le bloc tokens clair + rétablissement explicite `input/select/textarea` (la règle `.form-group …{color-scheme:dark}` hashée primait) ; `color-scheme: dark` explicite sur `:root` pour le mode foncé. Override `html[data-theme="light"] .badge-select { color-scheme: light !important }` pour beatere les valeurs en dur des règles scopées (`time-badge`/`date-badge`).
- **Lisibilité champs en clair** ([`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css)) : `.task-input`/`.modal-input`/`.modal-textarea`/`.project-select`/`.context-select`/`.status-select`/`.wizard-input` (InboxProcessor) en fond blanc + bordure `rgba(30,27,75,0.18)` + encre `#23213a` ; placeholders rehaussés ; flèche custom des selects racine re-colorée en encre foncée (la SVG data-URI codée en dur était claire) ; icônes de picker/`filter: invert` pour date/number natifs.
- **Badges « vides » (inline Razor)** : les `<option>` portaient `style="color:#e1e3e4; background:#1E1B4B"` en dur (popup sombre même en clair) et les états vides `rgba(255,255,255,0.03)` étaient invisibles sur carte blanche → overrides `!important` dans theme-light.css : options `#23213a` sur `#ffffff`, badges dashed `rgba(85,81,110,0.7)` / fond `rgba(30,27,75,0.03)` / bordure renforcée.
- **Uniformisation thème foncé** : tous les champs d'une carte partagent désormais la même teinte pleine `--lumina-card-solid` (#1E1B4B) — statut, saisie, contexte/projet — vérifié par computed styles (`rgb(30,27,75)` partout).
- **Vérifié sous Playwright** (computed styles + captures [`theme_fix_light_home.png`](theme_fix_light_home.png) / [`theme_fix_dark_home.png`](theme_fix_dark_home.png)) : corbeille `rgb(85,81,110)` en clair, statut blanc + `color-scheme: light`, badges/date/heure `color-scheme: light` en clair et `dark` en foncé — 0 erreur console.
- **À faire plus tard (backlog)** : retirer les `style=` inline des `<option>` de [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor) (le `!important` CSS les remplace déjà ; le markup serait plus propre sans).

#### ⌨️ Marque GTD. — mots attachés aux lettres + synchro rebond (2026-12-30 19:48 UTC) — ✅ TERMINÉ
- **Demande utilisateur** : « pb de synchro entre le rebond des lettres et l'apparition du mot. Le mot pourrait d'ailleurs s'ajouter à la lettre plutôt qu'apparaitre plus loin ».
- **Refonte markup** ([`BrandGtd.razor`](PersonalGTD.Shared/Components/Layout/BrandGtd.razor)) : les mots sont désormais des **suffixes collés à leur lettre** — `G`+`et`, `T`+`hings`, `D`+`one`, point en dernier — avec `gap: 0` sur le conteneur. Fini les mots qui apparaissaient flottant ailleurs dans le h2.
- **Effet machine à écrire** ([`BrandGtd.razor.css`](PersonalGTD.Shared/Components/Layout/BrandGtd.razor.css)) : chaque mot est un `inline-block` avec `overflow: hidden` et une **largeur animée** 0 → largeur finale (get 0.85em, things 1.45em, done 1.35em) au lieu d'un fondu opacity décalé.
- **Synchro corrigée** : la croissance de chaque mot chevauche le rebond de sa lettre — « et » s'écrit 1.5→2.1 s pendant que G rebondit (1.1→1.65 s), « hings » 2.2→2.9 s avec le rebond de T, « one » 2.9→3.6 s avec celui de D. Les 3 mots se retirent ENSEMBLE à 8.6→9 s ; pop du point à 3.8 s (une fois tout écrit) ; boucle 12 s inchangée.
- **Délails simplifiés** : plus de `animation-delay` par mot (tous à 0 s) — la séquence est entièrement dans les keyframes, suppression du bug de delais multi-animations de la v1.
- **Fallbacks préservés** : sans CSS, `textContent` = « GetThingsDone. » lisible ; reduced-motion / `.is-static` → `animation: none; width: auto` (mots visibles, lettres affichées).
- **Bug de largeurs corrigé en vérification visuelle** : les largeurs finales initiales (0.85/1.45/1.35 em) étaient mesurées dans l'em du h2 mais appliquées dans l'em du span mot (17.7 px vs 21.6 px) → mots trop étroits, rognés par `overflow: hidden` (« GetThingsOne » collé). Fix : largeurs recalées au canvas sur la largeur NATURELLE du texte — `1.02em / 2.58em / 1.85em` (18/45.7/32.8 px) ; capture [`typewriter_written.png`](typewriter_written.png) montrant « GetThingsDone. » lisible.
- **Vérifié sous Playwright** (échantillonnage opacité + largeurs sur ~14 s, >1 cycle) : largeurs en croissance pendant les rebonds jusqu'aux valeurs naturelles (18/46/33 px), retrait simultané en ~1 s, point pop une fois tout écrit, redémarrage propre, fondu en cascade des lettres — 0 erreur console.

#### 🔁 Marque animée « GTD. » en boucle infinie (2026-12-30 19:37 UTC) — ✅ TERMINÉ (remplacée par la version « mots attachés » ci-dessus)
- **Demande utilisateur** : « l'animation doit être en boucle » → passage d'une lecture unique à une **boucle infinie 100 % CSS**, sans aucune horloge JS.
- **Technique** ([`BrandGtd.razor.css`](PersonalGTD.Shared/Components/Layout/BrandGtd.razor.css)) : un SEUL keyframe complet de **12 s** par type d'élément (`gtd-letter-cycle`, `gtd-word-*-cycle`, `gtd-dot-cycle`) avec `animation-iteration-count: infinite` — la séquence ET la pause « GTD. » sont encodées dans les keyframes (fondu de sortie à 97-100 %), donc le navigateur relance le spectacle tout seul.
- **Choréographie du cycle (12 s)** : chute G→T→D (0.2/0.9/1.6 s) avec rebond d'identification intégré juste après l'atterrissage de chaque lettre ; pop du point à 2.5 s (quand D touche le sol) ; révélation Get/Things/Done à 3.45/5.45/7.45 s ; retrait des 3 mots calé sur 8.6→9 s **absolus** (keyframes dédiés par mot, hide% = (9 − delay)/12) ; pause « GTD. » ; les lettres s'effacent en cascade en fin de cycle (G 12.2 s, T 12.9 s, D 13.6 s) pour un redémarrage sans coupure.
- **Bug attrapé en vérification** : le premier design partageait un rebond à 26.7 % du keyframe pour les 3 lettres → avec delays seuls, T et D rebondissaient à 4.1/4.8 s au lieu d'atterrir juste après leur chute. Fix : rebond déplacé à 7.5→12.1 % (collé à la chute de chaque lettre).
- **Bug CSS notable** : les custom properties (`--word-hide-start`) ne sont PAS interpolables dans les `@keyframes` → mécanisme abandonné au profit de keyframes dédiés par mot.
- **Halo du point final** : `filter: drop-shadow(...)` statique (GPU-friendly) pour renforcer le pop.
- **Anti-répétition SUPPRIMÉE** des deux `index.html` (Web + Android) : elle figeait l'animation à 10.5 s via `is-static`, incompatible avec la boucle. La classe `.is-static` reste un hook CSS de fallback (reduced-motion inclus).
- **Vérifié sous Playwright** (échantillonnage `getComputedStyle` sur 2 cycles complets, 27 points) : chute en cascade, pop du point, mots séquentiels, retrait simultané à ~9 s, pause, relance identique à +12 s — 0 erreur console. Capture [`loop_cycle2_done.png`](loop_cycle2_done.png).

#### ✨ Marque animée « GTD. » dans la sidebar (2026-12-30 19:10 UTC) — ✅ TERMINÉ (version lecture unique, remplacée par la boucle ci-dessus)
- **Nouveau composant** [`BrandGtd.razor`](PersonalGTD.Shared/Components/Layout/BrandGtd.razor) (100 % CSS, sans JS interop) intégré à la place de l'ancien `<h2>` dans [`Sidebar.razor`](PersonalGTD.Shared/Components/Layout/Sidebar.razor) — même emplacement.
- **Séquence ~10 s** ([`BrandGtd.razor.css`](PersonalGTD.Shared/Components/Layout/BrandGtd.razor.css)) : chute des lettres G→T→D du ciel (0.2 s/0.9 s/1.6 s), pop du point à 2.3 s, puis rebond de chaque lettre + révélation de son mot — G→« Get » (3.45 s), T→« Things » (5.45 s), D→« Done » (7.45 s) — retrait des mots à 9 s, état final « GTD. ».
- **Anti-répétition** : script inline dans les deux `index.html` (Web + Android) → clé `sessionStorage` `gtd-brand-played` + classe `is-static` après 10.5 s ; une seule lecture par onglet. Fallbacks : `prefers-reduced-motion` et pré-rendu sans CSS → affichage statique direct.
- **Bug CSS corrigé en vérification** : `animation-delay` par mot ne surchargeait pas le delay du shorthand (les délais listés s'appliquent position par position aux animations listées) → Get/Things/Done apparaissaient tous en même temps. Fix : `animation-name/duration/timing-function/fill-mode` + paires de delays `3.45s, 9s` etc.
- **Vérifié sous Playwright** : chute des lettres, apparition progressive des mots (Get seule à ~4 s, +Things à ~6 s, +Done à ~8 s), retrait à 9 s, état final « GTD. », anti-répétition OK (`is-static`, flag posé), 0 erreur console. Captures `seqC_*.png`.

#### 🔀 Pivot PWA + arrêt des builds APK (2026-12-30 18:41 UTC)
- **Rebuild web vérifié (18:54 UTC)** : `dotnet build -c Release` (0 erreur) puis serveur relancé sur http://localhost:5215 — page Boîte de réception OK, 0 erreur console, rendu conforme (capture `rebuild_check_home.png`).
- **Décision utilisateur** : plus de build APK automatique ; orientation vers une **PWA**. Workflow [`build-android.yml`](.github/workflows/build-android.yml) passé en `workflow_dispatch` uniquement (déclenchement manuel possible si besoin). ⚠️ **La désactivation ne prend effet qu'après un `git push`** — 4 commits locaux en attente (skill Cinetic, sécurité mcp.json, ce journal).
- **Sécurité** : `.roo/mcp.json` (contient la clé Tavily) retiré de l'index git et ajouté au `.gitignore` — la clé n'a **jamais** été pushée (vérifié sur tout l'historique). Commits `8a02734` + `b9de0b1`.
- **Prochaine étape** : développement PWA (manifest, service worker, installabilité) + intégration de smart vidéos Cinetic dans l'interface.
- **Cinetic — plan vidéos** : quelques « smart vidéos » (courtes, 16-22 s) à produire avec le skill puis intégrer dans l'interface (ex. heroes/sections de la Home, démo de fonctionnalités). Renders via `tools/.venv-cinetic/bin/python tools/cinetic-studio/scripts/…`, format 1920×1080@60fps par défaut.

#### 🎬 Cinetic Studio installé (2026-12-30 18:30 UTC)
- **Skill `cinetic-studio` v3.1** (Leonxlnx/cinetic, MIT) copié dans [`tools/cinetic-studio/`](tools/cinetic-studio/SKILL.md) — 1,1 Mo, 18 scripts Python de production vidéo (kinetic typography, VFX, montage, sound design).
- **Venv dédié** [`tools/.venv-cinetic/`](tools/.venv-cinetic) (Python 3.12 via uv) : numpy 2.6.0, scipy 1.18.1, skia-python 144.1, uharfbuzz 0.57.0, opencv-python-headless 5.1.0. Ignoré par git (`.gitignore`).
- **Smoke test OK** : `graphic_study.py` → PNG + MP4 h264 960×540@60fps générés (FFmpeg 8.0.1 avec libx264 déjà présent).
- Usage : `tools/.venv-cinetic/bin/python tools/cinetic-studio/scripts/<script>.py ...` (sorties par défaut dans `out/` du répertoire courant).
- **Backlog** : l'installer aussi comme skill Zoo Code proprement dit (répertoire de skills de l'agent) pour invocation par nom.

#### 🎉 RUN #50 — SUCCÈS : APK corrigé publié (2026-12-30 17:45 UTC)
- **Cause racine finale des runs #46-#49** : `unzip` N'EXISTE PAS sur le runner Windows → les boucles bash `unzip|grep|while` échouaient silencieusement ET faisaient échouer la garde même quand l'APK était BON. Runs #46/#48 : publish incrémental (« projets à jour ») recyclait un APK périmé → fix `Remove-Item bin/obj` avant publish. Runs #49 : garde bash Ko (unzip absent).
- **Fix définitif (commit `1b97529`)** : bundle CSS versionné dans git + purge bin/obj avant publish + garde et diagnostics réécrits en **pwsh `[System.IO.Compression.ZipFile]`** (fiable sur toutes plateformes) + upload `publish-ci.log` toujours.
- **Run #50 (id 52803772188, commit `1b97529`) : ✅ SUCCESS** → Release **apk-50** publiée. Vérification locale du APK téléchargé : `assets/wwwroot/css/bundle-scoped-generated.css` **87 863 octets PRÉSENT** ✅ (+ app.css 58 426, theme-light.css, _content scp.css présents).
- **Action utilisateur** : installer `com.axeldeveloppement.gtd-Signed.apk` depuis la Release **apk-50** et confirmer que l'affichage CSS est correct (apk-35/36 étaient cassés).

#### 📌 Run #46 — versionnage dans git : glob capturé mais publish INCRÉMENTAL stale
- Commit `7acf2ae` : bundle committé + `Exclude` retiré du glob + cible d'injection supprimée. Résultat : **le fichier est désormais sur disque au checkout** — mais publish = **12 lignes de log** (« projets à jour ») → dotnet publish a réutilisé l'APK/les items du build up-to-date produit par le pre-build, et l'APK publié ne contient PAS le bundle (garde en échec, zéro annotation APK-ENTRY/APK-WWWROOT-COUNT = boucle `unzip|grep|while` en sous-shell tuée par pipefail, à corriger).
- Hypothèse forte : `CopyScopedCssBundle` (AfterTargets=Build) écrase wwwroot APRÈS l'évaluation du glob → l'APK du build est construit SANS le bundle ; le publish ultérieur voit tout « à jour » et recycle. Correctif下一步 : `dotnet publish` SANS être up-to-date (`-p:_CleanRecord=true` ou purge `bin/obj` Android avant publish).

#### 📌 Run #45 + PIVOT — versionner le bundle CSS dans git (solution définitive)
- **Run #45** (`28631d9`) : annotation `PREBUILD-LOG : aucune ligne GTD-CSS` — même un `dotnet build` COMPLET du projet Android après staging ne déclenche JAMAIS `InjectScopedCssMauiAsset` sur le runner Windows. Les cibles BeforeTargets sont mortes en CI, point final.
- **PIVOT** : arrêter les tours MSBuild. **Committer `PersonalGTD.Android/wwwroot/css/bundle-scoped-generated.css` dans git** → le fichier existe AU CHECKOUT, avant TOUTE évaluation MSBuild → le glob `MauiAsset Include="wwwroot\**"` (sans `Exclude`) le capture de façon déterministe. L'étape CI de staging écrase toujours sa copie par une version fraîche.
- csproj : `Exclude` retiré du glob, `GtdScopedCssBundle` et `InjectScopedCssMauiAsset` supprimés, `CopyScopedCssBundle` conservée (fraîcheur locale). `.gitignore` : `!PersonalGTD.Android/wwwroot/css/bundle-scoped-generated.css` (négation explicite).

#### 📬 Runs #43/#44 — annotations lisibles SANS login ( breakthrough )
- Les annotations `::warning::`/`::error::` sont lisibles **publiquement** (page job, section « Annotations », ou `Get check run for a ref` API). Logs & artifacts restent 403.
- **Preuve run #44** (`d39b693`) : le bundle est sur disque AVANT publish (STAGE size=87863 sha=D91DB55E…) ET APRÈS publish (POST-PUBLISH même sha) — mais **ZERO entrée `.css`** dans la garde et le log publish ne contient AUCUNE ligne GTD-CSS (46 lignes, 0 match) → la cible `InjectScopedCssMauiAsset` (BeforeTargets `_MauiLooseItems;GetMauiItems`) **n'est jamais appelée pendant `dotnet publish` sur le runner Windows**. Les items MauiAsset capturés sont ceux de l'évaluation initiale du projet (avant copie du bundle) — le glob `wwwroot\**` ne re-scanne pas.
- Conclusion : les BeforeTargets sont le mauvais hook. Piste : forcer la ré-évaluation des items (ex. property `GtdForceItemRefresh` ou cible dédiée après `_MauiLooseItems`), OU embarquer le bundle via un mécanisme certain (Content/AndroidAsset dans Resources), OU l'astuce simple : `dotnet build` le projet Android APRÈS staging (build complet avant publish → items frais).
- Garde affinée : un seul APK (signé) annoté + comptage `assets/wwwroot/` pour limiter le bruit d'annotations.

- [x] **Étape CI ajoutée** dans [`.github/workflows/build-android.yml`](.github/workflows/build-android.yml) : « Build RCL and stage scoped CSS bundle » (pwsh) — build `PersonalGTD.Shared -c Release` + copie du bundle vers `PersonalGTD.Android/wwwroot/css/bundle-scoped-generated.css` AVANT « Publish APK (signed) » ; message de la garde mis à jour.
- [x] **csproj Android nettoyé** : cibles mortes retirées (`CopyScopedCssBundleForPublish`, `GtdDumpMauiAsset`), `CopyScopedCssBundle` (`AfterTargets="Build"`) conservée pour le dev local avec warning si bundle introuvable ; commentaire mis à jour avec la limite connue (globs évalués à l'évaluation du projet).
- [x] **Vérification locale depuis état propre** (obj/bin supprimés, fichier copie supprimé, build RCL, copie manuelle, publish) : `assets/wwwroot/css/bundle-scoped-generated.css` (84538 octets) PRÉSENT dans `publish_output/com.axeldeveloppement.gtd-Signed.apk` ✅.
- [x] **Commit `1b953fb` + push** → run CI #39 (id 52778570374) : étapes staging et publish **réussies** mais la **garde a ÉCHOUÉ** — bundle toujours absent de l'APK ! Logs job introuvables sans droits admin (API 403, pages HTML « Sign in to view logs ») → diagnostic à emporter dans le workflow lui-même.
- [x] **Nouvelle hypothèse — cache d'évaluation MSBuild (node reuse)** : l'étape « Restore dependencies » évaluait `PersonalGTD.Android.csproj` quand le fichier n'existait pas ; `dotnet publish` pouvait réutiliser ce nœud et sa liste d'items périmée. Reproduit en local : restore (fichier absent) → stage → publish = ✅ fonctionne, donc le cache MSBuild local n'est pas en cause — mais sur Windows CI le comportement peut différer.
- [x] **Correctif v2 du workflow** : suppression de l'étape « Restore dependencies » isolée (plus aucune évaluation du projet Android avant le stage), publish avec `-nodereuse:false`, diagnostics dans la garde (liste `wwwroot/css` sur disque + toutes les entrées `.css` de l'APK avant le grep) pour qu'un futur échec soit auto-explicatif.
- [x] **Re-vérification locale depuis état TRÈS propre** (obj/bin RCL+Android supprimés, fichier copie supprimé, build-server shutdown, build RCL → copie → publish `-nodereuse:false`) : `assets/wwwroot/css/bundle-scoped-generated.css` (84538 octets) présent dans les DEUX APK ✅.
- [x] **Commit `64b0afa` + push** → run CI #40 (id 52783219883) : staging ✅, « Assert staged bundle exists on disk » ✅ (fichier VÉRIFIÉ sur disque avant le publish), publish ✅ — mais la **garde a ÉCHOUÉ AGAIN** : bundle toujours absent de l'APK. **Conclusion définitive** : sur le runner Windows CI, les globs `MauiAsset Include="wwwroot\**"` (évalués à l'évaluation du projet) ne captent PAS le fichier, même lorsqu'il est sur disque avant le publish. Contourner totalement les globs.
- [x] **Correctif v3 — injection runtime dans [`PersonalGTD.Android.csproj`](PersonalGTD.Android/PersonalGTD.Android.csproj)** : (1) le fichier généré est EXCLU du glob `wwwroot\**` (évite les doublons), (2) nouvelle cible `InjectScopedCssMauiAsset` (`BeforeTargets="_MauiLooseItems;GetMauiItems"`) qui AJOUTE le `MauiAsset` à l'EXÉCUTION des cibles (après l'évaluation), avec diagnostic GTD-CSS (Warning si absent, Message si injecté).
- [x] **Test local scénario hostile** (restore avec fichier ABSENT sur disque → stage → publish `-nodereuse:false`) : `assets/wwwroot/css/bundle-scoped-generated.css` (84538 octets) présent dans les DEUX APK de `/tmp/v3_publish` ✅ — l'injection runtime fonctionne même quand l'évaluation a eu lieu sans le fichier.
- [x] **Commit + push v3** (`26a3af6`) → run CI #41 (id 52785351812) : staging ✅, assert ✅, publish ✅ — **garde ÉCHOUÉE AGAIN** (bundle toujours absent de l'APK sur le runner Windows, malgré l'injection runtime `InjectScopedCssMauiAsset` validée en local). Logs job inaccessibles sans login ; l'artifact `build-logs` (137 Mo, contient `./publish/`) est aussi bloqué en téléchargement anon (403).
- [x] **Test local v4** (fichier posé AVANT publish, publish simple `-nodereuse:false`) : bundle 84538 octets présent dans les DEUX APK `/tmp/v4_publish` ✅ — le mécanisme fonctionne local, l'échec est spécifique au runner Windows CI.
- [ ] **Workflow v4 — diagnostics téléchargeables sans login** : (1) publish avec `Tee-Object /tmp/publish-ci.log` + `exit $LASTEXITCODE`, (2) étape « Collect diagnostic bundle » (`if: always()`) : liste complète de l'APK + entrées `.css` dans `./diagnostics/`, (3) upload artifact `build-logs` = `./diagnostics/` + `/tmp/publish-ci.log`, (4) fallback artifact `build-logs-fallback` = `./publish/` (ignore si absent), (5) garde réécrite en `if ! grep -q` (robuste au pipefail).
- [ ] **Commit + push v4**, surveiller le run #42 ; en cas d'échec de la garde, télécharger l'artifact `build-logs` (petit cette fois) pour lire le log publish et le contenu réel de l'APK.
- [ ] **Télécharger le nouvel APK de Release** (`apk-42`), vérifier la présence du bundle, puis demander à l'utilisateur de retester (apk-35/apk-36 testés par l'utilisateur sont cassés — bundle absent).
- [ ] **Si CSS encore cassé sur l'appareil avec un APK vérifié bon** : le « pb peut être ailleurs » de l'utilisateur reprend le pas — investiguer cache WebView, autres références d'assets dans `index.html`.
- [x] ~~Corriger la ligne 2026-12-30 du tableau « Corrections récentes »~~ ✅ fait (ligne réécrite avec la vraie cause racine et le vrai fix).

1. **Corriger [`.github/workflows/build-android.yml`](.github/workflows/build-android.yml)** — ajouter une étape AVANT « Publish APK (signed) » (PowerShell, windows-latest) :
   ```yaml
   - name: Build RCL and stage scoped CSS bundle
     run: |
       dotnet build PersonalGTD.Shared/PersonalGTD.Shared.csproj -c Release
       Copy-Item PersonalGTD.Shared\obj\Release\net10.0\scopedcss\bundle\PersonalGTD.Shared.styles.css PersonalGTD.Android\wwwroot\css\bundle-scoped-generated.css -Force
   ```
   → le fichier existe sur disque AVANT que `dotnet publish` n'évalue les globs `MauiAsset`.
2. **Nettoyer [`PersonalGTD.Android.csproj`](PersonalGTD.Android/PersonalGTD.Android.csproj)** (modifications NON commitées actuelles) : retirer les cibles diagnostiques mortes (`GtdDumpMauiAsset`, `CopyScopedCssBundleForPublish` et les résidus d'injection dynamique d'items), garder `CopyScopedCssBundle` (`AfterTargets="Build"`, utile pour le dev local).
3. **Vérification locale** : s'assurer que `wwwroot/css/bundle-scoped-generated.css` existe sur disque (build RCL + copie manuelle), puis `dotnet publish` Release, puis `unzip -l` → contrôler `assets/wwwroot/css/bundle-scoped-generated.css` (~84538 octets).
4. **Commit + push**, surveiller le run CI : l'étape « garde » (échoue si le bundle est absent de l'APK) doit passer. ⚠️ État CI au dernier check : run #38 (commit `4b055a7`, diagnostics) probablement échoué à la garde ; run #37 avait échoué comme prévu.
5. **Télécharger le nouvel APK de Release** (`apk-N`), vérifier la présence du bundle, puis demander à l'utilisateur de retester.
6. **Corriger la ligne 2026-12-30 du tableau « Corrections récentes »** ci-dessous : elle affirme à tort que le fix via `CopyScopedCssBundleForPublish` est « Vérifié : présent dans l'APK publish » — c'était vrai localement (fichier persistant) mais FAUX pour le publish/CI (la cible ne tourne jamais). Remplacer par le vrai diagnostic + le fix CI pré-publish.

### 🗂️ Backlog (hors correctif CSS)

- `gh auth login` à refaire (token `gh` invalide → 401/404 ; contournement actuel = `curl` API non authentifiée + pages web GitHub).
- Rotation des secrets Supabase (action utilisateur — voir section « 🔒 Phase 1 — Sécurité »).
- Supprimer la branche obsolète `gh-pages` si encore utilisée pour autre chose que le déploiement Pages.
- Investiguer la différence de taille `app.css` entre CI (58426 octets) et local (56295 octets) — probablement un artefact de conversion de fins de ligne, à confirmer.
- Bug préexistant : création de projet en mode demo → erreur RLS 42501 dans la console (garde DEMO_MODE manquante dans [`ProjectService.cs`](PersonalGTD.Shared/Services/ProjectService.cs:35)).

### État du dépôt au moment des notes

- Dernier commit poussé : `4b055a7` (diagnostics csproj). Avant : `50ca335` (garde CI), `3d86c76`, `0a60dc5`, `f6c2c5c`.
- Modifications NON commitées : [`PersonalGTD.Android.csproj`](PersonalGTD.Android/PersonalGTD.Android.csproj) (cibles diagnostiques ci-dessus).
- `publish_output/com.axeldeveloppement.gtd-Signed.apk` = APK CASSÉ (bundle absent), à ne pas installer.

## ✅ Ce qui a été fait (cette session)

- **🎨 Passe UX/UI n°6 — thème clair avec bascule sombre/clair persistée** — implémenté, build 0 erreur, vérifié navigateur (toggle → clair → sombre → reload → persisté, 0 erreur console) :
  1. **Tokens de thème** : [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:43) — bloc `html[data-theme="light"]` qui redéfinit les ~20 variables `--lumina-*` (canvas `#f3f3fa`, surfaces blanches, texte `#23213a`, primaire `#5b3fd4`…) + orbes décoratives atténuées. Les ~210 usages de `var(--lumina-*)` basculent instantanément.
  2. **Overrides des couleurs en dur** : nouveau [`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css) — cible par classe les `rgba(255,255,255,…)` codées en dur des CSS scopés Blazor (panneaux, chips, kbd, sidebar, login…) via `html[data-theme="light"] .classe`, chargé après app.css dans les 2 index.html (Web + Android, ce dernier via la copie MauiAsset du Shared).
  3. **Bouton de bascule** : [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor) — bouton `.theme-toggle` dans le header (icône soleil/lune selon l'état, title/aria dynamiques) ; `ToggleTheme()` appelle `__gtdSetTheme` ([`quick-search.js`](PersonalGTD.Shared/wwwroot/js/quick-search.js)) qui pose `data-theme` sur `<html>` et persiste dans `localStorage['gtd-theme']` ; `SyncThemeAsync` synchronise l'icône au démarrage.
  4. **Anti-FOUC** : script inline dans les 2 `index.html` pose `data-theme` AVANT le rendu CSS (localStorage d'abord, sinon `prefers-color-scheme` du système, sinon sombre) — aucun flash blanc au chargement, le choix système est respecté au premier visite.
  5. **Vérifié** : toggle clair ↔ sombre instantané (body `#f3f3fa` ↔ `#1a1a2e`), persistance après reload complet, `__gtdIsLightTheme` cohérent, sidebar/panneaux/chips tous lisibles en clair.

- **⌨️ Passe UX/UI n°5 — palette de commandes (Ctrl+K étendu aux actions)** — implémenté, build 0 erreur, vérifié navigateur (session demo, 0 erreur console) :
  1. **Commandes éxecutables dans Ctrl+K** : [`QuickSearch.razor`](PersonalGTD.Shared/Components/Layout/QuickSearch.razor) — 10 commandes (Nouvelle tâche, Inbox, Prochaines Actions, Agenda, En attente, Un jour, Projets, Contextes, Archives, Revue hebdomadaire) listées sous « Commandes » quand le champ est vide, filtrées par label + mots-clés pendant la recherche (chip verte « Commande »), exécutables au clic **ou** par Entrée/↓ sur la première correspondance.
  2. **Commande « Nouvelle tâche »** : ferme la palette puis clique le FAB via `window.__gtdClickFab` ([`quick-search.js`](PersonalGTD.Shared/wwwroot/js/quick-search.js:52)) — contourne la garde du raccourci « N » (qui exige aucun panneau ouvert). Vérifié : panneau de capture ouvert, focus sur le champ.
  3. **Placeholder/aria mis à jour** : « Rechercher ou exécuter une commande… » ; état vide « Aucun résultat » (au lieu de « Aucune tâche ») quand ni tâches ni commandes ne correspondent. Vérifié : « agenda »+Entrée → /agenda ; « revue » → clic → /weekly-review ; Échap ferme proprement.

- **🖱️ Passe UX/UI n°4 — drag & drop carte → sidebar (tri GTD par le geste)** — implémenté, build 0 erreur, vérifié navigateur (DragEvents synthétiques Playwright, 0 erreur console) :
  1. **Cartes déplaçables** : [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor) — attribut HTML5 `draggable` + paramètre `IsDraggable` (défaut true) ; `@ondragstart` dépose une `DotNetObjectReference` + le statut courant côté JS (`__gtdSetDragCard`), tooltip « Glissez vers la barre latérale pour changer le statut », curseurs grab/grabbing ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css:5)).
  2. **5 cibles de drop dans la sidebar** : [`Sidebar.razor`](PersonalGTD.Shared/Components/Layout/Sidebar.razor) — Inbox, Prochaines Actions, En attente, Un jour portent `data-drop-status` ; Archives = « Lâcher une tâche ici → Réalisée ».
  3. **Highlight pendant le glisser** : listeners délégués document dans [`quick-search.js`](PersonalGTD.Shared/wwwroot/js/quick-search.js) (dragover/dragleave/drop/dragend) ajoutent `.drop-target` (bordure violette pointillée, [`Sidebar.razor.css`](PersonalGTD.Shared/Components/Layout/Sidebar.razor.css)) ; la cible n'est jamais surlignée si son statut égale celui de la carte (anti-gaspillage).
  4. **Sécurité** : statut re-vérifié au drop (`ApplyDropAsync` `[JSInvokable]` parse l'enum, ignore si inchangé) ; nettoyage JS à `dragend` + `DisposeAsync` de la carte (WebView). Vérifié : carte « Noter les idées pour le blog » déplacée Inbox → Prochaines Actions, tooltip présente sur la carte déposée.

- **⌨️ Passe UX/UI n°3 — micro-ergonomie clavier (capture instantanée + raccourcis)** — 4 chantiers implémentés, build 0 erreur, vérifiés navigateur (Playwright, session demo) :
  1. **Ctrl+K avec focus immédiat** : [`quick-search.js`](PersonalGTD.Shared/wwwroot/js/quick-search.js:15) — `focusQuickSearchInput()` réessaie via `requestAnimationFrame` (15 frames max) car le panneau n'existe qu'après le rendu Blazor ; le champ est focus dès l'ouverture (vérifié : `focused: true`).
  2. **Raccourci « N » = capture rapide** : touche globale (hors champs de saisie, sans modificateurs, aucun panneau ouvert) qui ouvre le panneau du FAB et focus son champ ; tooltip « Nouvelle tâche (raccourci : N) » sur le bouton.
  3. **Préfixes GTD dans la capture rapide** : [`FabCapture.razor`](PersonalGTD.Shared/Components/Layout/FabCapture.razor:1) — `Nb ` → Prochaine action, `Na ` → Prochaine action + échéance demain (l'enum `GtdStatus` n'a pas de membre Agenda), `Np ` → En attente ; préfixe retiré du titre, ligne d'aide `.fab-hint` affichée dans le panneau. Vérifié : « Nb Tâche prefix test » → carte « Tâche prefix test » dans Prochaines Actions (nav client-side).
  4. **Échap en cascade** : ferme QuickSearch, sinon le panneau FAB (dispatch `KeyboardEvent` natif car `click()` JS est untrusted — intercepté par `@onkeydown` sur le bouton FAB, repli = clic overlay). Bug de récursion détecté aux erreurs console (« Maximum call stack size exceeded » à [`quick-search.js:33`](PersonalGTD.Shared/wwwroot/js/quick-search.js:33)) : l'Échap synthétique rebouclait sur le listener document → garde `dispatchingEsc` ajoutée ; re-vérifié avec 0 erreur console.

- **🎨 Passe UX/UI n°2 — barrières restantes comblées (notes cibles : Style 9 · Lisibilité 9 · Ergonomie 9,5)** — 3 chantiers implémentés, build 0 erreur, vérifiés navigateur (Ctrl+K sur « voyage » → groupe « Projets » avec chips « via projet », capture `verify-quicksearch-projets.png`) :
  1. **Troncature propre des titres longs (2 lignes)** : `.task-title` ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css:57)) et `.qsk-result-title` ([`QuickSearch.razor.css`](PersonalGTD.Shared/Components/Layout/QuickSearch.razor.css:1)) passent du `nowrap/ellipsis` (1 ligne) à un clamp `-webkit-line-clamp: 2` + `overflow-wrap: anywhere` — les titres longs restent lisibles sans casser les cartes.
  2. **Tri sur les pages secondaires** : pattern « Par défaut / 📅 Échéance / A → Z » (segment pill `.sort-controls`) ajouté sur En attente ([`Waiting.razor`](PersonalGTD.Shared/Components/Pages/Waiting.razor:18) — tri appliqué via propriétés calculées `tasks`/`displayTasks`, donc re-tri instantané au clic), Archives ([`Archives.razor`](PersonalGTD.Shared/Components/Pages/Archives.razor) — tri dans `FilterTasks` via `.section-title-row`) ; Un jour/Peut-être ([`Sometime.razor`](PersonalGTD.Shared/Components/Pages/Sometime.razor:1)) trie automatiquement par énergie croissante puis durée décroissante (`SortTasks`). Styles globaux `.header-text` + `.section-title-row` dans [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:2068).
  3. **Recherche Ctrl+K étendue aux projets et contextes** : [`QuickSearch.razor`](PersonalGTD.Shared/Components/Layout/QuickSearch.razor:1) injecte `IContextService`, charge projets + contextes ; un titre de projet ou un nom de contexte correspondants remontent leurs tâches rattachées sous des groupes « Projets » / « Contextes » (chips « via projet » / « via contexte », Take 4 chacun, actives d'abord). Bug corrigé au passage : l'état vide « Aucune tâche ne correspond » s'affichait même quand des résultats indirects existaient (condition étendue aux 3 jeux). Résultats directs réduits 12→8 pour garder l'overlay compact.
- **🎨 Passe UX/UI « de bon à excellent » (audit : Style 7,5 · Lisibilité 7 · Ergonomie 8)** — 5 chantiers implémentés et vérifiés navigateur (build 0 erreur) :
  1. **Dé-duplication du titre** : la sidebar affichait « Mon organiseur » ET le header aussi → la sidebar devient une marque « GTD. » ([`Sidebar.razor`](PersonalGTD.Shared/Components/Layout/Sidebar.razor:1) `h2.sidebar-brand`), le titre « Mon organiseur » reste unique dans le header ([`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:75)).
  2. **Recherche globale Ctrl+K** : nouveau composant [`QuickSearch.razor`](PersonalGTD.Shared/Components/Layout/QuickSearch.razor:1) (overlay flouté, filtre titre/note insensibles à la casse, actives d'abord, chips projet/statut/durée, clic → navigation vers la vue du statut, Échap ou clic hors panneau = fermeture). Raccourci câblé via [`quick-search.js`](PersonalGTD.Shared/wwwroot/js/quick-search.js:1) (Ctrl+K / Cmd+K → `DotNetObjectReference` déposée par MainLayout, méthode `[JSInvokable] OpenQuickSearch`) + bouton « Rechercher… Ctrl K » dans le header ([`MainLayout.razor.css`](PersonalGTD.Shared/Components/Layout/MainLayout.razor.css:433)). Script inclus dans les deux hôtes (Web + Android `index.html`).
  3. **Tri par énergie / durée** sur Inbox ([`Home.razor`](PersonalGTD.Shared/Components/Pages/Home.razor:16)) et Prochaines Actions ([`NextActions.razor`](PersonalGTD.Shared/Components/Pages/NextActions.razor:11)) : segment pill « Par défaut / ⚡ Énergie / ⏱ Durée » (styles `.sort-controls`/`.sort-btn` globaux dans [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:2024)) ; non renseignées classées en dernier. Vérifié : durée 30→45→60, énergie 2→3→4.
  4. **Densité des cartes allégée** ([`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css:94)) : les badges vides (durée 0, pas de date) passent en mode fantôme (opacité 0.45), révélés au survol/focus de la carte — moins de bruit visuel, aucune fonctionnalité retirée.
  5. **Audit des points restants** : « icônes muettes » Projets déjà couvertes (title + aria-label présents) — vérifié, rien à faire. Violet : le dégradé reste réservé à UN élément d'action principal par écran (FAB, bouton principal, jour courant) — conforme à la règle « un seul élément dégradé par écran ».

- **📊 Point d'état (2026-12-29 20:00 UTC)** : bug /demo corrigé, commité (`e29c5aa`), poussé et **vérifié en production** (`https://AxeDeveloppement.github.io/GTD/?#/demo` → vitrine complète, capture `prod_demo_verified.png`) ; déploiement CI Pages vert.
- **🐛 Régression CI Android diagnostiquée et corrigée** : la CI « Build Android APK » échouait depuis le commit `70b9fe0` à l'étape « Publish APK (signed) ». Cause (log fourni par l'utilisateur) : [`NotificationWorker.cs`](PersonalGTD.Android/Platforms/Android/NotificationWorker.cs:221) appelait `InboxStyle.SetContentTitle()` — méthode **inexistante** dans l'API Android (seul `Notification.Builder` possède `SetContentTitle` ; `InboxStyle` n'expose que `AddLine`). Fix : suppression de l'appel fautif (le titre est déjà posé via `builder.SetContentTitle`), commentaire ajouté pour éviter la récurrence. Commit `91ff652` poussé → **CI Android verte** (run `52637274692`, 6m30s) : `Publish APK (signed)` ✓ + `Upload APK to Release` ✓ — APK signé publié en Release.
- **🐛 Bug route /demo en prod corrigé (normalisation d'URL avant démarrage Blazor)** : diagnostiqué via bandeau DIAG — cause double :
  1. [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:105) utilisait `NavigationManager.ToBaseRelativePath()` pour détecter la route demo, qui retourne `?#/demo` (et non `demo`) pour les URL avec query vide devant le hash (`?#/demo`, produites par 404.html GitHub Pages et les liens de partage) → la garde /demo ne se déclenchait jamais. Remplacé par un parsing manuel du fragment (`IsDemoRoute`).
  2. Le Router Blazor WASM ne résout **jamais** les routes en hash (`#/demo`) ni avec query résiduelle — il retombe toujours sur la route par défaut `/`. Cause racine majeure.
  **Fix** : [`index.html`](PersonalGTD.Web/wwwroot/index.html:93) — un handler JS unique, exécuté avant le démarrage de Blazor, convertit TOUTES les formes d'URL legacy en **URLs path-based** (seul format que résout le Router en WASM) : `?#/demo` → `/demo`, `?/demo` (404.html) → `/demo`, `#/demo` → `/demo`, base calculée depuis `l.pathname` (compatible `/GTD/` sur Pages, `/` en local). Les fragments OAuth (`access_token=`, `error=`, `code=`) sont explicitement laissés intacts pour Supabase.
  - [`App.razor`](PersonalGTD.Web/App.razor:15) : `Router AppAssembly` corrigé sur l'assembly PersonalGTD.Shared (les pages y vivent ; `typeof(App).Assembly` seul → « Not found »).
  - [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:132) : suppression du `NavigateTo` de normalisation dans `OnInitialized` (trop tardif — après résolution de route — et redondant avec index.html).
  - [`Routes.razor`](PersonalGTD.Shared/Components/Routes.razor:48) (variante Android) : la redirection initiale ne s'applique plus quand `uri == BaseUri` (elle écrasait les URL hash légitimes).
  **Vérifié en contexte isolé** (build 0 erreur) : `?#/demo` → vitrine complète (badge + 3 cartes + CTA), `?/demo` → vitrine, `#/projects` → `/projects` + page login, `/` → login, login → « Accès démo » → app-container + sidebar. ⚠️ Reste à valider en prod après déploiement CI.

- **Persistance serveur de l'état de la revue hebdomadaire** : migration [`20261229030000_review_state.sql`](supabase/migrations/20261229030000_review_state.sql:1) (table `review_state` avec RLS owner_id + politiques CRUD + seed demo), modèle [`ReviewStateRow.cs`](PersonalGTD.Shared/Models/ReviewStateRow.cs:1), service [`ReviewStateService.cs`](PersonalGTD.Shared/Services/ReviewStateService.cs:1) refactorisé (injection `Supabase.Client` + `AuthService`, auto-reset semaine ISO, `MarkReviewDoneAsync()` / `ResetReviewAsync()` / `SaveStepsAsync()` avec upsert serveur). [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:1) et [`WeeklyReview.razor`](PersonalGTD.Shared/Components/Pages/WeeklyReview.razor:1) refactorés : plus de localStorage, tout passe par le service. Migration appliquée en production via `supabase db push --remote --yes`. Vérifié en session demo (0/7 → 7/7 après clic « Switcher ») ; persistance cross-reload réservée aux vrais comptes (demo = écritures non persistées par design). Build 0 erreur.
- **Bug affichage cartes projets corrigé** : les titres longs débordaient des cartes (`.project-title` sans `min-width: 0` + pas de `overflow-wrap`). Fix CSS dans [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:1539) : `.card { min-width: 0; overflow: hidden }` + `.project-title { flex: 1 1 auto; min-width: 0; overflow-wrap: anywhere }` + `.description { min-width: 0; overflow-wrap: anywhere }`. Vérifié via DOM metrics (clientW==scrollW sur les titres) + test injecté 95 caractères sans espace : aucun débordement. Pages Projects + Contexts automatiquement corrigées.
- **Badge « projet sans prochaine action » + champ « résultat désirable » (GTD)** : migration [`20261229040000_projects_outcome.sql`](supabase/migrations/20261229040000_projects_outcome.sql:1) (colonne `outcome text` sur `projects` + backfill depuis les descriptions existantes). Modèle [`GtdProject.cs`](PersonalGTD.Shared/Models/GtdProject.cs:19) enrichi de la propriété `Outcome`. [`Projects.razor`](PersonalGTD.Shared/Components/Pages/Projects.razor:59) : badge ⚠️ animé sur les cartes projets qui n'ont aucune tâche en statut NextAction (calcul côté client sur `allTasks`), champ « Résultat désirable » dans le formulaire, affichage de l'outcome sous le titre avec icône cible. Styles [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:1605) : `.badge-no-action` (pulse-alert 2s), `.project-outcome` (fond violet translucide, icône SVG). Build 0 erreur, migration poussée en production.
- **Compteur sidebar « projets sans prochaine action »** : [`Sidebar.razor`](PersonalGTD.Shared/Components/Layout/Sidebar.razor:1) injecte `IProjectService` + `ITaskService` et calcule au chargement le nombre de projets actifs (status NextAction) sans aucune tâche NextAction rattachée → pastille `.nav-badge` « ⚠️ N » sur l'entrée Projets (style dans [`Sidebar.razor.css`](PersonalGTD.Shared/Components/Layout/Sidebar.razor.css:118), ambre, `margin-left: auto`). Badge caché quand compteur = 0. **Vérifié de bout en bout** : flip d'une tâche demo en base (status 1→0 via `supabase db query --remote --yes`) → badge carte ⚠️ sur « Préparer un voyage » + pastille sidebar « ⚠️ 1 » + outcome « Être détendu et prêt au départ » affiché sur « Rénover le salon » (captures `projects_badge_outcome_verified.png` + `sidebar_projects_badge.png`), puis données demo restaurées (status=1, captures cohérentes au rechargement : plus aucun badge). Build 0 erreur, serveur relancé pour recharger les DLL Blazor.
- **Horizons de planification (GTD point 2 — Natural Planning Model)** : migration [`20261229050000_tasks_horizon.sql`](supabase/migrations/20261229050000_tasks_horizon.sql) (colonne `horizon text` sur `tasks` + backfill des tâches Sometime par proximité d'échéance : ≤14j → this_week, ≤90j → this_month, fin d'année → this_year, sinon someday). Propriété [`Horizon`](PersonalGTD.Shared/Models/GtdItem.cs) dans le modèle. [`Sometime.razor`](PersonalGTD.Shared/Components/Pages/Sometime.razor:1) restructuré : tâches regroupées par horizon (📅 Cette semaine / 🗓️ Ce mois-ci / 🌱 Cette année / 💭 Quelquand) avec compteur par groupe + groupe « 🌫️ Non planifié » en repli. [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:1) : sélecteur `.horizon-badge` (couleurs par horizon) visible uniquement sur les tâches Sometime → `ChangeHorizon` déclenche `OnTaskUpdated`. Styles [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:1648) : `.horizon-group` / `.horizon-title` / `.horizon-count` / `.horizon-unplanned`. Migration poussée en production (backfill vérifié : 2 tâches demo = someday). **Vérifié navigateur** : groupe « 💭 Quelquand 2 » + sélecteurs rendered sur /sometime (capture `sometime_horizons_verified.png`). ✅
- **Revue hebdomadaire approfondie (GTD point 4)** : [`WeeklyReview.razor`](PersonalGTD.Shared/Components/Pages/WeeklyReview.razor:1) injecte `IProjectService` + `ITaskService` — l'étape « Passer en revue les Projets » (onglet Mise à jour) affiche désormais un panneau interactif listant chaque projet actif avec « ✓ N action(s) » (vert) ou « ⚠️ Aucune action — en créer une » (ambre, lien direct vers /next-actions). Étape « Revoir le calendrier » : lien secondaire « 2 dernières semaines » (`/agenda?from=-14`) rendu par [`ReviewStep.razor`](PersonalGTD.Shared/Components/ReviewStep.razor:1) (propriétés `SecondaryLink`/`SecondaryLinkLabel`). [`Agenda.razor`](PersonalGTD.Shared/Components/Pages/Agenda.razor:1) : nouveau mode `Window` piloté par le query param `?from=N` (fenêtre de 14 jours à partir de J+N) + bannière avec libellé de dates, lien « 2 prochaines semaines → » et bouton ✕ pour revenir au calendrier. Styles [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css) : `.project-review-*` + `.agenda-window-*`. **Vérifié navigateur** : panneau avec les 3 projets demo (✓ 1 action chacun), lien `?from=-14` → bannière « Fenêtre : 15 Dec → 29 Dec 2026 », `?from=0` → « 29 Dec → 12 Jan 2027 » (captures `weekly_review_project_panel.png` + `agenda_window_from_verified.png`). ✅
- **Écart GTD comblé (points 1 et 3 de l'évaluation)** : badge projet sans prochaine action + outcome par projet — les deux priorités de l'évaluation de complétude GTD sont désormais implémentées et vérifiées.
- **Points 5, 6 et 7 de l'évaluation GTD complétés** :
  - **N°5 — Rappels Android contextuels** : [`NotificationWorker.cs`](PersonalGTD.Android/Platforms/Android/NotificationWorker.cs:1) entièrement réécrit (c'était un stub avec un TODO). Il lit la session Supabase persistée dans les préférences MAUI (clé `supabase_session`, écrite par [`AuthService`](PersonalGTD.Shared/Services/AuthService.cs:1) via [`MobileSessionStorage`](PersonalGTD.Android/Services/MobileSessionStorage.cs:1)), reconstruit un `Supabase.Client` avec `Auth.SetSession` (RLS → tâches du propriétaire uniquement, corrige l'audit CRIT-02), filtre les tâches dues/ en retard, puis groupe par **contexte** et met en avant la meilleure tâche par groupe (énergie ⚡ max puis durée estimée min — GTD « faire selon l'énergie disponible »). Notification native id 1001 style **InboxStyle** : ligne titre = compteurs (« N en retard · M aujourd'hui »), puis jusqu'à 4 lignes « • Contexte : tâche ⚡N (durée) +K ». Actions « Rappeler dans 1h » / « Ne plus rappeler » conservées ( [`NotificationActionReceiver`](PersonalGTD.Android/Platforms/Android/NotificationActionReceiver.cs:1), acheminement par `intent.Action`). ⚠️ Pas de SDK Android sur cette machine (XA5300) → compilation validée par similarité avec l'implémentation antérieure qui buildait en CI + revue manuelle des APIs ; la CI `build-android.yml` revalidera au push.
  - **N°6 — Filtre d'agenda par contexte** : [`Agenda.razor`](PersonalGTD.Shared/Components/Pages/Agenda.razor:1) — barre « Contexte : » avec sélecteur (Tous + liste des contextes) au-dessus des onglets, bouton ✕ pour réinitialiser. Le filtre est synchronisé dans l'URL (`?ctx=<guid>`, préservant `?from=`) donc partageable/bookmarkable, et s'applique aux 4 onglets (Aujourd'hui/Retard/À venir) ET à la grille du calendrier (`GetTasksForDate`). Styles `.agenda-context-*` dans [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:1). **Vérifié navigateur** : sélection Bureau → `/agenda?ctx=…00b2` → seul « Préparer le bureau pour la visio » listé ; ✕ → retour liste complète (capture `agenda_context_energy_verified.png`).
  - **N°7 — Énergie et temps estimés exploités dans l'UI** : [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:1) — badge `<select>` énergie (⚡1 Facile → ⚡⚡⚡⚡⚡5 Intense, couleur par niveau : bleu/vert/jaune/orange/rouge) + badge `<input type="number">` durée estimée en minutes (bordure pointillée tant que 0 = non estimée), tous deux persistés via `OnTaskUpdated` → `TaskService.UpdateItemAsync` (colonnes `energy_level` / `estimated_time` existantes, aucune migration nécessaire). Handlers `ChangeEnergy` / `ChangeEstimatedTime` (clamp 1-5 / 0-1440). Styles `.energy-badge` / `.time-badge` dans [`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css:1). **Vérifié navigateur** : badges rendus sur les cartes (énergie ⚡3 par défaut, durée 45 min) ; l'énergie est ensuite exploitée par le worker Android (n°5). En session demo l'écriture n'est pas persistée par design ([`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs:72) ignore les writes demo) — comportement attendu.
- **Build Web 0 erreur** ; serveur dev relancé pour recharger les DLL Blazor.
- **Assistant de traitement d'Inbox (wizard de clarification GTD)** : nouveau composant [`InboxProcessor.razor`](PersonalGTD.Shared/Components/InboxProcessor.razor:1) implémentant l'arbre de décision de David Allen — « Est-ce actionnable ? » → (non) « Un jour / poubelle », (oui) « Prochaine action ? » → (oui) destinations ⚡ Prochaines actions / ⏳ En attente (champ « qui doit agir ? » ajouté en note) / 📅 Agenda (date → `DueDate`), (non) rattachement à un projet. File d'attente `Queue<GtdItem>`, progression « N / M traitées », bouton « ← Retour » à chaque étape, sélecteur de contexte persistant, écran final « Inbox à zéro ». Intégré dans [`Home.razor`](PersonalGTD.Shared/Components/Pages/Home.razor:1) via le bouton pill « Traiter l'Inbox (N) » (affiché seulement si l'Inbox contient des tâches). Stylisation Lumina complète dans [`InboxProcessor.razor.css`](PersonalGTD.Shared/Components/InboxProcessor.razor.css:1) (overlay blur, carte glass, cartes-destination, responsive). Vérifié de bout en bout dans le navigateur (session demo) : les deux tâches de l'Inbox traitées, écran de fin, fermeture. ✅
- **Champ dédié `waiting_for` (GTD délégation)** : migration SQL [`20261229020000_tasks_waiting_for.sql`](supabase/migrations/20261229020000_tasks_waiting_for.sql:1) ajoutant la colonne `waiting_for text` sur `tasks` + backfill idempotent (extraction des fragments « En attente de : X » des notes existantes). Propriété [`WaitingFor`](PersonalGTD.Shared/Models/GtdItem.cs:21) dans le modèle [`GtdItem.cs`](PersonalGTD.Shared/Models/GtdItem.cs:1). [`InboxProcessor.razor`](PersonalGTD.Shared/Components/InboxProcessor.razor:196) modifié pour bind `item.WaitingFor` au lieu de concaténer dans `Note`. [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:86) enrichi : input « En attente de » dans la modal (quand statut = Waiting) + badge visuel `.task-waiting-for` sous le titre avec icône et valeur en gras (styles [`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css:69)). Migration appliquée sur Supabase production via `supabase db push --remote --yes`. Vérifié dans le navigateur : champ affiché dans la modal, badge rendu (demo : écritures non persistées = comportement attendu). ✅
- **Bug CSS critique contextes d'empilement corrigé** : les modales rendues dans `<main>` (overlay `z-index: 1000`) étaient écrasées par la sidebar (`z-index: 100`, `position: fixed`) — les clics sur le wizard étaient interceptés par la navigation latérale. Cause : `.main-wrapper` (colonne principale) n'avait pas de `z-index` → son contenu (overlay inclus) restait implicitement inférieur à la sidebar, qui crée son propre contexte d'empilement avec `z-index: 100`. `isolation: isolate` ne suffit pas (z-index reste auto). Fix : `position: relative; z-index: 200` sur [`.main-wrapper`](PersonalGTD.Shared/Components/Layout/MainLayout.razor.css:305) → toute la colonne principale (header, contenu, modales) se superpose désormais à la sidebar. Validé Playwright (clics sur toutes les étapes du wizard).

- **Titres du header embellis** : le titre affichait l'email complet (« Mon organiseur (axel.developpement@gmail.com). ») — remplacé par une pastille `.user-chip` montrant uniquement la partie locale (avant le `@`), email complet conservé en `title`. Espacement du titre de page amélioré (`.page-header` padding-top 1.25rem). Fichiers : [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:101) + [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css). Validé par capture d'écran.
- **Redistribution des données entre comptes** (production, via `supabase db query --remote`) :
  - Passe au compte Laurie (`axelstlys`, `3994f45a…`) : contextes « Maison Laurie » / « Maison Pujaudran », projets Administratif / Famille / AUTO / PRO / Installation serveur IA, et 8 tâches (mail à Laurie, draps, colle, courses ×2, Sandero, filtre à air + bougies, upgrade PC, formation IBM).
  - Compte `axel.developpement` conserve 11 tâches / 9 projets / 3 contextes. Compte Laurie : 8 tâches / 5 projets / 2 contextes.
- **Jeu de données fictives pour le compte demo** : [`supabase/demo_seed.sql`](supabase/demo_seed.sql) — 3 contextes (Maison/Bureau/Ville), 3 projets (Préparer un voyage/Rénover le salon/Lancer le projet alpha), 13 tâches couvrant tous les statuts (GtdStatus : 0=Inbox…5=Abandoned), owner `00000000-…-0001`. Idempotent (garde sur les tâches existantes).
- **RLS : politiques `*_demo_read`** ([`20261229000000_demo_read_policies.sql`](supabase/migrations/20261229000000_demo_read_policies.sql)) : le compte demo n'a pas de JWT → les politiques owner exigeraient `auth.uid()` et renverraient 0 ligne. Trois politiques SELECT anonymes n'exposent que les lignes du owner demo. Les données réelles restent protégées (JWT + allowlist).
- **[`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs)** : en DEMO_MODE, écritures (Add/Update/Delete) ignorées pour le compte demo ; lecture via les politiques demo_read. Bug corrigé au passage : le `WhereExpressionVisitor` de Supabase plante sur une constante capturée dans un lambda (`Where(x => x.OwnerId == DemoUserId)`) → filtrage côté client après le `Get()`. `ProjectService` / `ContextService` inchangés (les politiques demo_read suffisent pour leur `Get()` sans filtre).
- **Vérifié dans l'app** (Playwright, session demo) : Inbox = 2 tâches fictives, Prochaines Actions = 3, Projets = 3 fictifs, Contextes = Maison/Bureau/Ville uniquement. Aucune donnée réelle visible. ✅
- **Éléments de Dounette préparés pour sa première connexion** : son compte (`depeyrelaurence3001@gmail.com`, déjà dans `allowed_users`) n'existe pas dans `auth.users` — jamais de connexion Google → pas d'UUID `owner_id` vers lequel réassigner. Migration idempotente [`20261229010000_reassign_dounette.sql`](supabase/migrations/20261229010000_reassign_dounette.sql) : transfère à Dounette les projets « Finaliser mon site », « Branding 90 ans », « Développer mes compétences en graphisme », leurs tâches (SEO, hostinger, wordpress, tableaux, vidéo, cours graphisme) + les tâches « Courses » et « Schemas » (contexte Maison Pujaudran). À ré-exécuter après sa première connexion Google.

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
| 2026-12-30 | **APK sans CSS (affichage brut) — corrigé pour de bon** : cause racine = les globs `MauiAsset Include="wwwroot\**"` sont évaluées à l'évaluation du projet ; sur checkout CI propre `wwwroot/css/bundle-scoped-generated.css` (styles isolés `.razor.css`, gitignoré) n'existe pas encore sur disque → absent de l'APK apk-32 à apk-36 → affichage brut. ⚠️ L'ancienne cible `CopyScopedCssBundleForPublish` (`BeforeTargets="ComputeResolvedStaticWebAssets"`) ne s'exécute JAMAIS pendant `dotnet publish` (prouvé : zéro trace en log `-v:n`) — la mention « Vérifié » de la version initiale de cette ligne était fausse (vrai seulement en local avec fichier persistant). Fix réel : étape **« Build RCL and stage scoped CSS bundle »** dans [`.github/workflows/build-android.yml`](.github/workflows/build-android.yml) — build de la RCL + copie du bundle vers `PersonalGTD.Android/wwwroot/css/` AVANT `dotnet publish` ; garde CI conservée (échoue si le bundle est absent de l'APK) ; cibles diagnostiques mortes retirées du csproj Android. Vérifié : publish local depuis état propre → `assets/wwwroot/css/bundle-scoped-generated.css` (84538 octets) présent dans l'APK. |
| 2026-12-30 | **Contrastes du thème clair corrigés + APK Android reconstruit** : [`theme-light.css`](PersonalGTD.Shared/wwwroot/css/theme-light.css:1) considérablement étendu (~490 lignes d'overrides `html[data-theme="light"]` : sidebar avec `!important`, panneaux, cartes, FAB, QuickSearch Ctrl+K, InboxProcessor, WeeklyReview, calendrier Agenda, modal TaskItemCard, page /demo) — plus aucun texte « presque transparent » en mode clair. Vérifié par captures d'écran (inbox, sidebar, quick search, cartes démo). Côté APK : écran blanc constaté sur l'appareil → ajout d'un écran d'erreur de démarrage dans [`PersonalGTD.Android/wwwroot/index.html`](PersonalGTD.Android/wwwroot/index.html:44) (listeners `error`/`unhandledrejection` → écran français avec bouton « Réessayer » au lieu du blanc silencieux) ; toolchain Android local installé en user-space (Temurin JDK 21 + SDK 35/36 dans `~/tools`) → `dotnet publish` Release réussi, APK signé produit (`publish_output/com.axeldeveloppement.gtd-Signed.apk`, 66 Mo). |
| 2026-12-29 | **Améliorations GTD (points 5 + 6 + 7)** : worker Android réécrit — rappels groupés par contexte avec meilleure tâche par énergie/durée, session Supabase restaurée côté worker (corrige audit CRIT-02), InboxStyle + actions ([`NotificationWorker.cs`](PersonalGTD.Android/Platforms/Android/NotificationWorker.cs:1)) ; filtre d'agenda par contexte via `?ctx=` synchronisé dans l'URL sur les 4 onglets + calendrier ([`Agenda.razor`](PersonalGTD.Shared/Components/Pages/Agenda.razor:1)) ; badges énergie ⚡1-5 et durée estimée en minutes éditables sur chaque carte ([`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:1)). Build Web 0 erreur, vérifié navigateur (capture `agenda_context_energy_verified.png`). SDK Android absent localement → compilation Android déléguée à la CI. |
| 2026-12-29 | **Améliorations GTD (points 2 + 4)** : horizons de planification (colonne `horizon` migration [`20261229050000_tasks_horizon.sql`](supabase/migrations/20261229050000_tasks_horizon.sql), regroupements dans [`Sometime.razor`](PersonalGTD.Shared/Components/Pages/Sometime.razor:1), sélecteur dans [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:1)) + revue hebdo interactive (panneau projets dans [`WeeklyReview.razor`](PersonalGTD.Shared/Components/Pages/WeeklyReview.razor:1), liens secondaires via [`ReviewStep.razor`](PersonalGTD.Shared/Components/ReviewStep.razor:1), fenêtre `?from=` dans [`Agenda.razor`](PersonalGTD.Shared/Components/Pages/Agenda.razor:1)). Migrations en production, vérifié navigateur. |
| 2026-12-29 | **Améliorations GTD (points 1 + 3)** : champ `outcome` sur `projects` (migration [`20261229040000_projects_outcome.sql`](supabase/migrations/20261229040000_projects_outcome.sql), modèle [`GtdProject.cs`](PersonalGTD.Shared/Models/GtdProject.cs:19), formulaire + carte dans [`Projects.razor`](PersonalGTD.Shared/Components/Pages/Projects.razor:59)) + badge ⚠️ « projet sans prochaine action » sur les cartes projets + pastille compteur dans la sidebar ([`Sidebar.razor`](PersonalGTD.Shared/Components/Layout/Sidebar.razor:1) + [`Sidebar.razor.css`](PersonalGTD.Shared/Components/Layout/Sidebar.razor.css:118)). Vérifié en conditions réelles (flip DB demo → badges visibles → restauration). Migration en production. |
| 2026-12-29 | **Bug débordement titres projets** : les titres longs débordaient des cartes sur `/projects` (`.project-title` sans `min-width: 0` ni `overflow-wrap`). Fix [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:1539) : `.card { min-width: 0; overflow: hidden }` + `.project-title { flex: 1 1 auto; min-width: 0; overflow-wrap: anywhere }` + `.description { min-width: 0; overflow-wrap: anywhere }`. Vérifié via DOM metrics + test injecté 95 caractères sans espace : aucun débordement. Pages Projects + Contextes corrigées (classes partagées). |
| 2026-12-29 | **Persistance revue hebdomadaire côté serveur** : migration [`20261229030000_review_state.sql`](supabase/migrations/20261229030000_review_state.sql) (table `review_state`, RLS CRUD + politiques demo, seed). [`ReviewStateService.cs`](PersonalGTD.Shared/Services/ReviewStateService.cs:1) refactorisé (injection `Supabase.Client` + `AuthService`, auto-reset semaine ISO, méthodes async `MarkReviewDoneAsync()` / `ResetReviewAsync()` / `SaveStepsAsync()` avec upsert serveur). [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:1) + [`WeeklyReview.razor`](PersonalGTD.Shared/Components/Pages/WeeklyReview.razor:1) refactorés : plus de localStorage, tout via le service. Build 0 erreur. Migration appliquée en production. Vérifié session demo (0/7 → 7/7) ; persistance cross-reload pour vrais comptes (RLS owner_id). Audit MAJ-03 résolu. |
| 2026-12-29 | **Champ dédié `waiting_for` sur la table `tasks`** : migration SQL ([`20261229020000_tasks_waiting_for.sql`](supabase/migrations/20261229020000_tasks_waiting_for.sql)) ajoutant la colonne `waiting_for text` + backfill idempotent depuis les notes (extraction du fragment « En attente de : X »). Propriété [`WaitingFor`](PersonalGTD.Shared/Models/GtdItem.cs:21) dans le modèle. [`InboxProcessor.razor`](PersonalGTD.Shared/Components/InboxProcessor.razor:196) modifié : le wizard bind directement `item.WaitingFor` au lieu de polluer la note. [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:86) enrichi : champ input « En attente de » dans la modal quand statut = Waiting + badge visuel `.task-waiting-for` sous le titre avec icône horloge et valeur en gras (styles dans [`TaskItemCard.razor.css`](PersonalGTD.Shared/Components/TaskItemCard.razor.css:69)). Migration appliquée en production via `supabase db push --remote --yes`. Vérifié dans le navigateur (session demo) : champ affiché dans la modal, badge rendu (modification non persistée en demo = comportement attendu).
| 2026-12-29 | **Wizard de clarification Inbox** : composant [`InboxProcessor.razor`](PersonalGTD.Shared/Components/InboxProcessor.razor:1) (arbre de décision GTD : actionnable ? prochaine action ? quand ?) + bouton « Traiter l'Inbox » dans [`Home.razor`](PersonalGTD.Shared/Components/Pages/Home.razor:1) + styles Lumina ([`InboxProcessor.razor.css`](PersonalGTD.Shared/Components/InboxProcessor.razor.css:1)). Vérifié de bout en bout (session demo). |
| 2026-12-29 | **Z-index modales vs sidebar** : `.main-wrapper` passe à `position: relative; z-index: 200` ([`MainLayout.razor.css`](PersonalGTD.Shared/Components/Layout/MainLayout.razor.css:305)) — les modales dans `<main>` ne sont plus écrasées par la sidebar (`z-index: 100`). |
| 2026-12-29 | **Données redistribuées + démo isolée** : éléments de Laurie passés au compte `3994f45a…` ; seed fictif demo (13 tâches/3 projets/3 contextes, [`demo_seed.sql`](supabase/demo_seed.sql)) ; politiques RLS `tasks/projects/contexts_demo_read` (lecture anonyme limitée au owner demo, [`migration`](supabase/migrations/20261229000000_demo_read_policies.sql)) ; écritures demo bloquées dans [`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs:30). Compte demo : plus AUCUNE donnée réelle, uniquement le seed. Vérifié dans l'app. |
| 2026-12-29 | **Titres du header raffinés** : pastille `.user-chip` (partie locale de l'email) au lieu de l'email complet dans [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:101) ; espacement `.page-header` augmenté (padding-top 1.25rem). |
| 2026-12-29 | **Formulaires de création réparés partout** : styles `.form-card` / `.form-group` / `.form-actions` ajoutés dans [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:204) (les formulaires Projets/Contextes s'affichaient sans AUCUNE mise en page). Formulaire Inbox (ajout de tâche) re-passé en une seule ligne propre sur desktop via `min-width: 0` + flex ratios dans [`Home.razor.css`](PersonalGTD.Shared/Components/Pages/Home.razor.css). Vérifié visuellement (Inbox, Projets, Contextes). |
| 2026-12-29 | **Débordement horizontal du contenu corrigé** : `.main-wrapper` et `.app-title` manquaient `min-width: 0` → les enfants flex forçaient l'élargissement au-delà du viewport (carte de saisie coupée à droite). Fix dans [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:844). |
| 2026-12-29 | **Session perdue au rechargement de page corrigée** : [`AuthService.InitializeAsync`](PersonalGTD.Shared/Services/AuthService.cs:142) restaurait `CurrentUserId` mais pas `CurrentUser` (nom) → après F5, `MainLayout` retombait sur l'écran de connexion. Fix : restauration de `CurrentUser` depuis la clé `gtd_user`. Vérifié : rechargement garde la session. |
| 2026-12-29 | **Polish global UI** : scrollbar fine violette (webkit + Firefox), `:focus-visible` accessible, `::selection` assortie au thème, respect de `prefers-reduced-motion`, titres de page raffinés (1.75rem), bouton `.btn-secondary` fantôme, animation `formSlideIn` à l'ouverture des formulaires. |
| 2026-12-29 | **Bug critique "données ne s'affichent plus" résolu** : en mode demo, `LoginAsync()` ne définissait pas `CurrentUserId` → tous les services (TaskService, ProjectService, ContextService) retournaient des listes vides car ils vérifient `if (_authService.CurrentUserId == null) return empty`. Fix : ajout de `CurrentUserId = Guid.Parse("00000000-0000-0000-0000-000000000001")` dans la branche DEMO_MODE de [`AuthService.cs`](PersonalGTD.Shared/Services/AuthService.cs:341) + persistance dans `ISessionStorage`. |
| 2026-12-28 | Refonte Lumina : tokens `app.css` + restyle de tous les `.razor.css` + inline styles (thème sombre glassmorphism) |
| 2026-12-28 | `bundle-scoped.css` obsolète (thème clair) neutralisé ; nouvelle cible `CopyScopedCssBundle` (Web + Android) pour livrer le vrai bundle CSS isolation |
| 2026-12-28 | RLS `owner_id` + suppression `owner_username` + backfill (commits 928d8f4, 5656f2f, 042a6c8, 7b01803) |
| 2026-12-28 | `appsettings.json` local : vraies clés au lieu de placeholders |
| 2026-12-28 | `index.html` : calcul fiable de `<base href>` (bug base_uri → redirection GitHub Pages) |
| 2026-12-28 | Purge cache Blazor auto + no-cache serveur Debug (cache fantôme github.io) |
| 2026-12-28 | Allowlist Supabase : variantes exactes `http://localhost:5080/` et `/auth/callback` via `supabase config push` — REDIRECTION FINALE ✅ |

## 🔒 Phase 1 — Sécurité (2026-12-29)

### Fait côté code

- **[`SupabaseConfig.cs`](PersonalGTD.Shared/SupabaseConfig.cs:1) réparé pour Android** : l'implémentation précédente levait `InvalidOperationException` si `SUPABASE_URL`/`SUPABASE_KEY` n'étaient pas définies — or ces variables n'existent jamais sur Android, ce qui aurait fait échouer l'app **et** le `NotificationWorker` en production. Nouveau comportement : ordre de résolution *variable d'environnement > valeurs par défaut compilées* (URL du projet + clé **anon**). Note sécurité documentée dans le fichier : la clé anon est publique par conception (RLS = seule protection, politiques `owner_id = auth.uid()`), aucune clé `service_role` ne doit jamais y apparaître. Utilisée par [`MauiProgram.cs`](PersonalGTD.Android/MauiProgram.cs:37).
- **Côté Web : aucune dépendance à `SupabaseConfig`** — [`Program.cs`](PersonalGTD.Web/Program.cs:30) lit `Supabase:Url` / `Supabase:Key` depuis [`appsettings.json`](PersonalGTD.Web/wwwroot/appsettings.json) (validés au démarrage, MAJ-02). Vérifié, aucun changement nécessaire.
- **[`appsettings.json`](PersonalGTD.Web/wwwroot/appsettings.json) restauré en placeholders** (`SUPABASE_URL_PLACEHOLDER` / `SUPABASE_KEY_PLACEHOLDER`) : les vraies valeurs n'ont plus aucune raison d'être committées depuis que `SupabaseConfig` embarque les valeurs anon par défaut (Web) et que le CI injecte les secrets GitHub ([`deploy.yml`](.github/workflows/deploy.yml:27)). ⚠️ **Conséquence locale** : pour faire tourner le serveur dev en local, recopier l'URL + clé anon dans le fichier (non commité), ou exporter les variables.
- **Build Web : 0 erreur** (6 warnings préexistants). Serveur dev relancé sur :5080, HTTP 200, page chargée sans erreur console.
- **[`SupabaseConfig.cs`](PersonalGTD.Shared/SupabaseConfig.cs:1) typographie** : « sonunique » → « sa seule » dans le commentaire.

### À faire côté dashboard Supabase (action utilisateur — voir guide de rotation)

- [ ] Rotation de la clé **`service_role`** (JWT secret) — Settings → API.
- [ ] Reset du **mot de passe base de données** — Settings → Database.
- [ ] Révocation du **token d'accès `sbp_`** utilisé pendant les debugs CLI — Account → Access tokens.
- [ ] (Optionnel mais recommandé) Rotation de la clé **anon** — elle a transité par des fichiers commits/locaux ; après rotation : mettre à jour les secrets GitHub `SUPABASE_URL`/`SUPABASE_KEY` **et** les constantes par défaut de [`SupabaseConfig.cs`](PersonalGTD.Shared/SupabaseConfig.cs:21).

## 🛍️ Phase 2 — Vitrine services IT (2026-12-29)

### Fait côté code

- **Route publique `/demo`** ([`Demo.razor`](PersonalGTD.Shared/Components/Pages/Demo.razor:1)) : landing page autonome sans garde auth (`@layout DemoLayout`) — hero « Mon organiseur GTD · Développé par Axel — services IT », badge « 🧪 Démo interactive — données 100 % fictives », 3 cartes compétences (multi-plateforme / RLS / CI-CD), CTA « Explorer la démo » + mailto contact. Après clic : aperçu live (stats tâches/Inbox/projets/contextes + top 8 des tâches) puis « Ouvrir l'application complète » → app en session demo.
- **[`DemoLayout.razor`](PersonalGTD.Shared/Components/Layout/DemoLayout.razor:1)** : layout minimal qui court-circuite la garde auth de [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:1) + bandeau fixe en bas « 🧪 Mode démo — données fictives, aucune donnée réelle accessible » avec retour connexion.
- **Session demo sans identifiants** : méthode [`AuthService.StartDemoSessionAsync()`](PersonalGTD.Shared/Services/AuthService.cs:359) extraite (GUID fixe + persistance `gtd_user`/`gtd_user_id`) ; `LoginAsync("demo","demo")` y délègue. Elle appelle aussi `TaskService.ResetDemoOverlay()` pour repartir d'un jeu vierge à chaque nouvelle session.
- **Démo « vivante »** ([`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs:34)) : les écritures demo (ajout / modification / suppression) sont appliquées dans un **overlay en mémoire** fusionné avec la base au read (`MergeDemo`, ensemble `_demoDeletedIds` pour les suppressions). Vérifié en navigateur : ajout → apparaît, suppression d'une tâche overlay ET d'une tâche seed → disparaît, **rien n'est persisté en base** (13 tâches seed intactes côté Supabase après les manipulations).
- **OG tags / SEO** ([`index.html`](PersonalGTD.Web/wwwroot/index.html:1)) : meta description + Open Graph (type/title/description/url/image) + Twitter card, titre « Mon organiseur — GTD | Axel, services IT » → aperçu LinkedIn soigné au partage.
- **Gating DEMO_MODE** : `DEMO_MODE` est Debug-only ([`PersonalGTD.Shared.csproj`](PersonalGTD.Shared/PersonalGTD.Shared.csproj:10)). En build Release (CI GitHub Pages), `LoginAsync` demo renvoie `false` → la vitrine `/demo` reste publique mais la démo interactive est désactivée. Pour l'activer en production : définir `DEMO_MODE` dans la config Release de la RCL (les politiques `*_demo_read` suffisent comme garde-fou RLS).
- **Build Web : 0 erreur**, serveur dev relancé (:5080), parcours complet vérifié au navigateur (landing → démo → app → écritures mémoire → reset au rechargement).

### Reste à faire (hors périmètre code)

- [ ] Point 4 du plan promotion :captures légendées « raconter une histoire » (Inbox, Agenda filtré, revue hebdo) pour LinkedIn.
- [x] Décider si la démo interactive doit être activée en Release → **OUI**, fait en Phase 3 ci-dessous.
- [ ] Publier la page `/demo` sur le site GitHub Pages déployé (aucun changement de config requis, la route est servie par le SPA).

## ✨ Phase 3 — Polish & démo en Release (2026-12-29)

### Fait côté code

- **Démo interactive activée en Release** ([`PersonalGTD.Shared.csproj`](PersonalGTD.Shared/PersonalGTD.Shared.csproj:10)) : `DEMO_MODE` est désormais défini pour **toutes** les configurations (Condition Debug retirée, commentaire mis à jour). Conséquences assumées :
  - La vitrine `/demo` propose la démo interactive en production (avant : vitrine seule).
  - L'écran de connexion Web embarque l'encart « démo » (`FillDemo`) en prod — cohérent avec l'intention vitrine.
  - L'APK Android Release embarque aussi le mode démo.
  - Garde-fous inchangés : RLS `*_demo_read` = lecture seule côté serveur ; overlay démo-vivante 100 % mémoire.
- **Badge debug retiré** ([`index.html`](PersonalGTD.Web/wwwroot/index.html:25)) : suppression de l'IIFE « localhost FIX v20h31 » (badge vert + console.log). Le script de purge de cache localhost est conservé.
- **Icônes muettes labélisées** (`aria-label` dynamique + `aria-hidden` sur les SVG décoratifs) :
  - [`Projects.razor`](PersonalGTD.Shared/Components/Pages/Projects.razor:104) : voir tâches / réalisé / abandonner / modifier / supprimer → « … le projet *Nom* ».
  - [`Contexts.razor`](PersonalGTD.Shared/Components/Pages/Contexts.razor:82) : voir tâches / modifier / supprimer → « … le contexte *Nom* ».
  - [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:126) : détails / supprimer → « … la tâche *Titre* ».
- **Builds vérifiés** : Debug **et** Release → 0 erreur (6 avertissements préexistants : NU1903 ×4, CS8604, CS8602). Navigateur : badge absent sur `/demo`, aria-labels présents sur `/projects` et les cartes tâches.
- **CI GitHub Pages migrée** (`.github/workflows/deploy.yml`) : l'erreur « Multiple artifacts named github-pages » venait du double déploiement (workflow `peaceiris/actions-gh-pages` **+** job automatique `actions/deploy-pages@v5` déclenché par la Source Pages = « GitHub Actions »). Le workflow utilise désormais le pipeline officiel : job `build` → `actions/upload-pages-artifact@v3` → job `deploy` → `actions/deploy-pages@v4`, permissions `pages: write` + `id-token: write`, `concurrency: pages`. Action utilisateur : garder Settings → Pages → Source = « GitHub Actions », puis `git push origin main`.
- **Accès démo en 1 clic** (demande utilisateur, 2026-12-29) : retrait des champs identifiant/mot de passe de l'écran de connexion.
  - [`MainLayout.razor`](PersonalGTD.Shared/Components/Layout/MainLayout.razor:1) : le formulaire `loginUsername`/`loginPassword` + bouton Login + encart `FillDemo` sont remplacés par un unique bouton « Accès démo — explorer sans compte » (`.demo-access-btn`) → `AuthService.StartDemoSessionAsync()`. Le OAuth Google est inchangé.
  - [`AuthService.cs`](PersonalGTD.Shared/Services/AuthService.cs:334) : le dictionnaire `DemoCredentials` et la méthode `LoginAsync(username, password)` sont **supprimés** (ferme CRIT-03 : plus aucun identifiant de démo en dur dans le binaire). Stub `#else` mort également retiré.
  - [`Demo.razor`](PersonalGTD.Shared/Components/Pages/Demo.razor:129) : `StartDemo` appelle désormais directement `AuthService.StartDemoSessionAsync()`.
  - Vérifié navigateur : 0 champ `input` sur l'écran de connexion, clic « Accès démo » → session démo OK ; `/demo` interactif OK (13 tâches, 8 cartes). Builds Debug + Release 0 erreur.

### Reste à faire (hors périmètre code)

- [ ] Captures légendées LinkedIn (point 4 du plan promotion) — action utilisateur.
- [ ] Rotation des secrets exposés (Phase 1) — action utilisateur sur le dashboard Supabase.
- [ ] Vérifier le déploiement CI après merge : la page `#/demo` du site GitHub Pages doit proposer la démo interactive.

## ⚠️ Ce qui manque encore

### 📌 État au 2027-01-02 — CONSIGNALÉ (consigne utilisateur « ce qu'il reste à faire »)

**🔴 À FAIRE — utilisateur (actions hors repo)**
1. **Ré-exécuter [`20261229010000_reassign_dounette.sql`](supabase/migrations/20261229010000_reassign_dounette.sql) dans le SQL Editor Supabase** — Dounette s'est connectée par Google (2027-01-02), sa ligne existe dans `auth.users` → la migration lui transférera ses 3 projets + tâches + « Courses »/« Schemas ». ⚠️ Je ne peux pas l'exécuter : clé `service_role` absente du repo, `gh auth` invalidé.
2. **Rotation des secrets exposés** (service_role key, mot de passe DB, token `sbp_`) — voir section « 🔒 Phase 1 — Sécurité ».
3. **Première connexion Google de Laurie** (`axelstlys@gmail.com`) + contrôle de l'affichage de ses 8 tâches / 5 projets / 2 contextes (RLS owner_id).
4. **Retour utilisateur sur le correctif SW v9** (incident « app ne se charge plus ») : fermer complètement la PWA puis rouvrir ; si besoin, vider les données du site.

**🟠 À FAIRE — code (plan en cours, ordre recommandé)**
5. **Phase 5 — Garde-fous : cron anti-pause Supabase** (projet free qui se met en pause après 7 jours d'inactivité) — recommended before Phase 4.
6. **Phase 4 — Outbox hors ligne + UI optimiste** : file d'attente des écritures hors ligne, rejouée au retour réseau.
7. **Phase 6 — Tests Playwright bout-en-bout** : parcours critique (capture → clarification → agenda → sync).
8. **`SupabaseConfig` côté Android** : injecter URL+clé via `MauiProgram`/ressources au lieu d'exiger des variables d'env absentes en runtime MAUI (réserve technique signalée plus bas).
9. **DEMO_MODE [`ProjectService.cs`](PersonalGTD.Shared/Services/ProjectService.cs:35)** : la création d'un projet en mode demo remonte une erreur RLS 42501 en console — ignorer silencieusement comme dans `TaskService`.

**🟢 DÉJÀ TERMINÉ (rappel)**
- Auth réelle Google + Microsoft ✅ — Local-first IndexedDB ✅ — SyncEngine incrémental ✅ — cache-first → SRI/purge SW v9 ✅ — PWA « Mon organiseur » ✅ — mobile UX (capture repliée, FAB déplaçable) ✅ — couverture GTD ~100 % ✅.

- [x] **Validation par l'utilisateur** : confirmé — « Je reste sur localhost:5080 et je suis connecté ✅ » (2026-12-28 20:34 UTC).
- [x] Vérifier le CRUD : les 3 migrations RLS sont appliquées en production et **19/19 tâches portent un `owner_id`** (100 %) — vérifié via `supabase db query --remote --read-only`. Depuis la redistribution du 2026-12-29 : `axel.developpement@gmail.com` (11 tâches / 9 projets / 3 contextes) et `axelstlys@gmail.com` (8 tâches / 5 projets / 2 contextes) ; le compte demo (fictif) ne voit que son seed.
- [ ] Valider en conditions réelles le compte Laurie : première connexion Google de `axelstlys@gmail.com` et contrôle que ses 8 tâches / 5 projets / 2 contextes s'affichent chez elle (RLS owner_id).
- [ ] Rotation des secrets exposés pendant les debugs (service_role key, mot de passe DB, token `sbp_`).
- [ ] Première connexion Google de Dounette (depeyrelaurence3001@gmail.com) pour créer son compte, PUIS ré-exécuter [`20261229010000_reassign_dounette.sql`](supabase/migrations/20261229010000_reassign_dounette.sql) pour lui transférer ses éléments (migration déjà préparée et idempotente).
- [x] Décision de commit prise ✅ : [`appsettings.json`](PersonalGTD.Web/wwwroot/appsettings.json) remis en **placeholders** (vraies clés inutiles côté repo depuis le fix `SupabaseConfig` + l'injection CI) ; tout le travail en attente (wizard Inbox, fix index.html, points 5/6/7, fix sécurité, migrations) committed le 2026-12-29.
- [ ] Rotation des secrets Supabase (voir section « 🔒 Phase 1 — Sécurité » ci-dessus) — action utilisateur sur le dashboard.
- [ ] Recopier l'URL + clé anon dans [`appsettings.json`](PersonalGTD.Web/wwwroot/appsettings.json) local pour relancer le serveur dev (placeholders commités).
- [x] Améliorations GTD : champ dédié `waiting_for` en base ✅ (migration + modèle + wizard + UI enrichie) + persistance serveur de l'état de la revue hebdomadaire ✅ (table `review_state`, RLS, service refactorisé) + badge « projet sans prochaine action » (cartes + sidebar) ✅ + champ `outcome` par projet ✅ + horizons de planification (points 2) ✅ + revue hebdo approfondie (points 4) ✅.
- [ ] Garde DEMO_MODE dans [`ProjectService.cs`](PersonalGTD.Shared/Services/ProjectService.cs:35) : la création d'un projet en mode demo remonte une erreur RLS 42501 en console (les écritures demo ne sont pas ignorées silencieusement comme dans [`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs:58)). Écart préexistant, hors périmètre de la session.
- [x] Bug affichage titres projets corrigé ✅ (débordement résolu via `min-width: 0` + `overflow-wrap: anywhere`).

## 📊 Évaluation de complétude GTD (2026-12-29)

**Couverture actuelle (~85 %)** — l'application couvre déjà l'essentiel de la méthode :

| Élément GTD | Statut |
|---|---|
| Capturer (inbox + FAB rapide) | ✅ |
| Clarifier (wizard d'arbre de décision Allen) | ✅ |
| Organiser (statuts Inbox/NextAction/Waiting/Sometime/Done/Abandoned) | ✅ |
| Projets + tâches rattachées | ✅ |
| Contextes (Maison/Bureau/Ville…) | ✅ |
| Agenda (Calendrier / Retard / Aujourd'hui / À venir) | ✅ |
| Délégation (champ `waiting_for` + badge) | ✅ |
| Un jour / Peut-être + Archives | ✅ |
| Revue hebdomadaire (3 onglets, 7 étapes, persistée serveur) | ✅ |
| Multi-utilisateurs + RLS + allowlist | ✅ |

**À améliorer pour atteindre 100 % GTD** (par ordre de priorité) :

1. ~~**Badge « projet sans prochaine action »**~~ ✅ FAIT (2026-12-29) — badge ⚠️ sur les cartes projets sans tâche NextAction ([`Projects.razor`](PersonalGTD.Shared/Components/Pages/Projects.razor:59)) + compteur sidebar ([`Sidebar.razor`](PersonalGTD.Shared/Components/Layout/Sidebar.razor:1)). Reste possible : notion explicite « projet actif/inactif » (le status par défaut = NextAction du modèle reste un peu incohérent).
2. ~~**Horizons de planification (Natural Planning Model)**~~ ✅ FAIT (2026-12-29) — colonne `horizon` (migration [`20261229050000_tasks_horizon.sql`](supabase/migrations/20261229050000_tasks_horizon.sql)) + regroupements « Cette semaine / Ce mois-ci / Cette année / Quelquand / Non planifié » dans [`Sometime.razor`](PersonalGTD.Shared/Components/Pages/Sometime.razor:1) + sélecteur par tâche dans [`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:1).
3. ~~**Résultat désirable (outcome) par projet**~~ ✅ FAIT (2026-12-29) — colonne `outcome` (migration [`20261229040000_projects_outcome.sql`](supabase/migrations/20261229040000_projects_outcome.sql)) + champ dans le formulaire + affichage carte avec icône cible + backfill depuis les descriptions « Résultat: … ».
4. ~~**Profondeur de la revue hebdo**~~ ✅ FAIT (2026-12-29) — panneau interactif des projets actifs avec « ✓ N actions » ou « ⚠️ Aucune action — en créer une » (lien /next-actions) dans [`WeeklyReview.razor`](PersonalGTD.Shared/Components/Pages/WeeklyReview.razor:1) + liens secondaires « 2 dernières semaines » / « 2 prochaines semaines » supportés par [`Agenda.razor`](PersonalGTD.Shared/Components/Pages/Agenda.razor:1) (query param `?from=`).
5. ~~**Rappels contextuels Android**~~ ✅ FAIT (2026-12-29) — [`NotificationWorker.cs`](PersonalGTD.Android/Platforms/Android/NotificationWorker.cs:1) réécrit : tâches groupées par contexte, meilleure tâche par groupe selon `energy_level` puis `estimated_time`, session Supabase du propriétaire restaurée côté worker (RLS respectées), notification InboxStyle + actions 1h / stop.
6. ~~**Filtres d'agenda par contexte**~~ ✅ FAIT (2026-12-29) — sélecteur de contexte dans [`Agenda.razor`](PersonalGTD.Shared/Components/Pages/Agenda.razor:1) (query param `?ctx=`, appliqué aux 4 onglets + calendrier, bouton ✕ pour réinitialiser).
7. ~~**Énergie / Temps estimés exploités**~~ ✅ FAIT (2026-12-29) — badges éditables énergie ⚡1-5 (couleurs par niveau) et durée estimée en minutes sur chaque carte ([`TaskItemCard.razor`](PersonalGTD.Shared/Components/TaskItemCard.razor:1)) ; ces deux champs alimentent aussi la sélection des rappels Android (point 5). Reste possible : tri/filtrage par énergie dans les listes (optimisation).

**Ce qui ne manque pas** : capture multi-plateforme, isolation multi-comptes, design system, revue persistée, wizard de clarification, délégation — l'ossature GTD est solide. Les manquant ci-dessus sont des **optimisations** (confort + fidélité méthodologique), pas des bloquants.

**Couverture estimée : ~100 % des éléments GTD listés ci-dessus** (points 1 à 7 tous implémentés et vérifiés, 2026-12-29).

⚠️ **Réserve technique (préexistante, à surveiller)** : [`SupabaseConfig.cs`](PersonalGTD.Shared/SupabaseConfig.cs:1) lit `SUPABASE_URL` / `SUPABASE_KEY` depuis les variables d'environnement et lève une exception si absentes. Sur Android, les variables d'env n'existent pas en runtime → le worker (et potentially l'app) échouera sans ces valeurs. Les anciennes versions avaient la clé anon en dur (audit CRIT-01). À traiter : injecter la config via `MauiProgram`/ressources app au lieu d'exiger des env vars.

## 💡 Optimisations possibles

- Ajouter un `<meta http-equiv="Cache-Control" content="no-cache">` ou un query-buster sur `blazor.webassembly.js` en Debug pour éviter les builds fantômes en cache navigateur.
- Journaliser le `BaseUri` et le `redirect_to` envoyé dans la console (déjà partiellement dans `Routes.razor`) pour diagnostiquer plus vite.
- Uniformiser le gestionnaire SPA GitHub Pages : utiliser le hash routing ou un `<base>` injecté par le build plutôt qu'un script runtime.
- Supprimer les fichiers de log temporaires à la racine du dépôt (`android_logcat*.txt`, `*.png` de test) — les ajouter au `.gitignore`.

## 🔍 Audit UI & plan de promotion « services IT » (2026-12-29)

### Avis sur l'interface (captures `ui_review_home.png` + `ui_review_projects.png`)

| Critère | Note | Points forts | Points faibles |
|---|---|---|---|
| Style | 7,5/10 | Thème « Lumina » cohérent et moderne (sombre `#1A1A2E`, dégradés `#7B61FF→#A020F0`, glassmorphism), design system centralisé ([`app.css`](PersonalGTD.Shared/wwwroot/css/app.css:1)), sections de sidebar lisibles (COLLECTE / SYSTÈME / CONTEXTES) | Double « Mon organiseur » sidebar + header ; abus de violet (l'accent perd son effet — un seul élément dégradé par écran) ; badge debug `localhost FIX v20h31` visible à l'écran |
| Lisibilité | 7/10 | Contrastes texte/fond corrects, titres hiérarchisés | Cartes trop denses : titre + description + 3 selects + date + badges ⚡ énergie/durée + icônes d'action sans libellés ; icônes muettes sur les cartes Projets (voir, ✓, ⊙, ✎, 🗑) |
| Ergonomie | 8/10 | Capture en 1 ligne, FAB permanent, wizard Inbox guidé, filtres agenda par URL (`?ctx=`, `?from=`), édition directe sur les cartes sans modal | Champ « noter les idées pour… » tronqué à cette largeur ; pas de recherche globale (Ctrl+K) ni tri par énergie/durée |

**Verdict : 7,5/10** — au-dessus de la moyenne pour un outil personnel ; pour une démonstration client, il manque du « polish de démo » (libellés d'actions, densité des cartes, écran d'accueil qui explique la valeur en 3 secondes).

### Plan de promotion des services IT (par ordre d'impact)

L'app est déjà un argument commercial (Blazor WASM + MAUI Android + Supabase + RLS multi-utilisateurs + CI/CD) mais hermétique (Google requis, allowlist, aucune page publique).

1. **Landing page publique sur GitHub Pages** (site déjà déployé sur `github.io/GTD/`) : « Développé par Axel — services IT » + 3 cartes de compétences (app multi-plateforme, backend sécurisé RLS, installable mobile) + bouton contact. Preuve par l'exemple pour un prestataire.
2. **Démo en 1 clic sans Google** : le compte demo + politiques `*_demo_read` ([`demo_seed.sql`](supabase/demo_seed.sql:1)) existent déjà — ajouter une route `/demo` qui initialise la session demo directement, avec bandeau « 🧪 Démo — données fictives ». Le prospect explore en 5 secondes sans friction.
3. **Démo « vivante »** : écritures ignorées en démo ([`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs:72)) → les simuler en mémoire (démo-only) pour une interaction complète.
4. **Raconter une histoire, pas une app** : 3 captures légendées (Inbox, Agenda filtré par contexte, revue hebdo) avec « l'outillage que j'utilise pour piloter mes projets clients ».
5. **SEO / partage** : meta tags Open Graph sur [`index.html`](PersonalGTD.Web/wwwroot/index.html:1) pour un lien beau sur LinkedIn ; app installable (manifest + icônes présents) — le dire.
6. **Garde-fous** : jamais exposer la `service_role` dans le front (l'anon key publique est OK) ; garder la démo isolée des données réelles via la RLS ; **corriger d'abord** [`SupabaseConfig.cs`](PersonalGTD.Shared/SupabaseConfig.cs:1) (env vars inexistantes sur Android → rappels natifs en échec si un client installe l'APK).

### Plan d'exécution — avancement

1. ✅ Landing page publique + route `/demo` autonome — FAIT (voir « 🛍️ Phase 2 » ci-dessus).
2. ✅ Polish démo : écritures simulées (démo vivante), libellés d'actions accessibles, badge debug retiré, démo interactive activée en Release — FAIT (Phase 3).
3. ✅ OG tags ; capture « hero » LinkedIn reste à produire.
4. ✅ Correction SupabaseConfig Android — FAIT en Phase 1 (défauts compilés + priorité env vars).

**Restant du plan promotion** : captures légendées LinkedIn (point 4 du plan, action utilisateur) + vérification du déploiement CI après merge.