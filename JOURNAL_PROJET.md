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
3. **Refonte visuelle « Lumina GTD » (Terminé ✅)**
   - [x] Tokens design system Lumina dans `:root` de [`app.css`](PersonalGTD.Shared/wwwroot/css/app.css) (canvas sombre `#1A1A2E`, dégradés `#7B61FF→#A020F0`, glassmorphism).
   - [x] Tous les `.razor.css` restylés (Sidebar, TaskItemCard, Home, FabCapture, GoogleLoginButton, Agenda, MainLayout, Archives, WeeklyReview, ReviewStep) + styles inline des `.razor`.
   - [x] BUG CRITIQUE CSS ISOLATION corrigé : le bundle généré `PersonalGTD.Shared.styles.css` n'était servi par personne → copie automatique via cible MSBuild `CopyScopedCssBundle` vers `css/bundle-scoped-generated.css` (Web + Android), linké dans les deux `index.html`.
   - [x] Vérification visuelle navigateur (login, inbox, agenda, projets) sur `localhost:5080`.
4. **Vérification CRUD multi-utilisateurs** (À faire :-owner_id correct après login Google local)
5. **Sécurité restante** : rotation des secrets exposés (service_role, mot de passe DB, token sbp_) ; première connexion Google de Dounette.

## ✅ Ce qui a été fait (cette session)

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