# 📊 Analyse du projet PersonalGTD

**Date de l'analyse :** 28 décembre 2026
**Dépend de :** [`AUDIT_QA_PERSONALGTD.md`](AUDIT_QA_PERSONALGTD.md) (audit du 10 août 2026 — vérification de l'état actuel effectué à cette date)

---

## 1. 🎯 Objectif de l'application

**PersonalGTD** est une application personnelle de gestion des tâches (méthodologie GTD — Getting Things Done) permettant à un utilisateur unique ou à un petit groupe (2 utilisateurs mappés) de :

- **Capturer** des tâches (boîte de réception / Inbox)
- Les **organiser** en prochaines actions, projets, contextes, agenda, en attente, quelque part un jour
- Exécuter une **revue hebdomadaire** guidée
- Archiver les éléments terminés/abandonnés

Cibles : **Web (Blazor WebAssembly)** + **Android (MAUI Blazor Hybrid)**, déployés via GitHub Pages et GitHub Actions. Backend : **Supabase** (PostgreSQL + Auth Google OAuth).

---

## 2. 🏗️ Architecture

Solution `.NET 10` (note : [`AUDIT_QA_PERSONALGTD.md`](AUDIT_QA_PERSONALGTD.md) indique .NET 9 — le projet a été migré vers `net10.0`) avec 3 projets ([`PersonalGTD.sln`](PersonalGTD.sln)) :

| Projet | Type | Rôle |
|---|---|---|
| [`PersonalGTD.Shared/`](PersonalGTD.Shared/PersonalGTD.Shared.csproj) | Razor Class Library (`net10.0`) | Modèle métier, services, composants UI partagés (pages, layout) |
| [`PersonalGTD.Web/`](PersonalGTD.Web/PersonalGTD.Web.csproj) | Blazor WebAssembly (`net10.0`) | Hôte web — configuration Supabase via `appsettings.json` |
| [`PersonalGTD.Android/`](PersonalGTD.Android/PersonalGTD.Android.csproj) | MAUI Blazor Hybrid (`net10.0-android`) | Hôte Android — deep links OAuth, notifications, stockage local |

### Couche métier (`PersonalGTD.Shared`)

- **Modèles** : [`GtdItem.cs`](PersonalGTD.Shared/Models/GtdItem.cs) (table `tasks`), [`GtdProject.cs`](PersonalGTD.Shared/Models/GtdProject.cs), [`GtdContext.cs`](PersonalGTD.Shared/Models/GtdContext.cs), statut énuméré [`GtdStatus.cs`](PersonalGTD.Shared/Models/GtdStatus.cs)
- **Services** (pattern Interface + Implémentation) : [`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs), [`ProjectService.cs`](PersonalGTD.Shared/Services/ProjectService.cs), [`ContextService.cs`](PersonalGTD.Shared/Services/ContextService.cs) — tous isolés par `owner_username`
- **Auth** : [`AuthService.cs`](PersonalGTD.Shared/Services/AuthService.cs) — OAuth Google via Supabase + login démo conditionnel (`DEMO_MODE`)
- **Abstraction de session** : [`ISessionStorage.cs`](PersonalGTD.Shared/Services/ISessionStorage.cs) avec deux implémentations ([`WebSessionStorage.cs`](PersonalGTD.Shared/Services/WebSessionStorage.cs) localStorage, [`MobileSessionStorage.cs`](PersonalGTD.Android/Services/MobileSessionStorage.cs) MAUI Preferences)
- **Notifications** : [`NotificationService.cs`](PersonalGTD.Shared/Services/NotificationService.cs) + worker Android [`NotificationWorker.cs`](PersonalGTD.Android/Platforms/Android/NotificationWorker.cs)

### Pages GTD (routes)

`/` Inbox ([`Home.razor`](PersonalGTD.Shared/Components/Pages/Home.razor)) · `/next-actions` · `/projects` · `/contexts` · `/agenda` · `/waiting` · `/sometime` · `/archives` · `/weekly-review` · `/auth/callback`

### CI/CD (`.github/workflows`)

- [`deploy.yml`](.github/workflows/deploy.yml) : build Web + déploiement GitHub Pages (secrets `SUPABASE_URL` / `SUPABASE_KEY` injectés)
- [`build-android.yml`](.github/workflows/build-android.yml) : build APK Android + artifacts/releases

---

## 3. ✅ Ce qui a été fait / corrigé (vérification de l'audit d'août)

L'audit QA du 10 août 2026 ([`AUDIT_QA_PERSONALGTD.md`](AUDIT_QA_PERSONALGTD.md)) listait 6 vulnérabilités critiques et 8 problèmes majeurs. **Vérification de l'état actuel :**

| Problème audit | État actuel | Preuve |
|---|---|---|
| CRIT-02 : Worker récupérait toutes les tâches de tous les users | ✅ **Corrigé** — logique retirée, worker simplifié avec TODO | [`NotificationWorker.cs:15`](PersonalGTD.Android/Platforms/Android/NotificationWorker.cs) |
| CRIT-03 : Credentials démo en dur non conditionnels | ✅ **Corrigé** — bloqués par `#if DEMO_MODE` | [`AuthService.cs:313`](PersonalGTD.Shared/Services/AuthService.cs) |
| CRIT-04 : Update sans filtre `owner_username` | ✅ **Corrigé** — filtre ajouté sur Update et Delete | [`TaskService.cs:41`](PersonalGTD.Shared/Services/TaskService.cs) |
| MAJ-01 : `Task.Run(...).GetResult()` dans le worker | ✅ **Corrigé** — plus de blocking calls | [`NotificationWorker.cs`](PersonalGTD.Android/Platforms/Android/NotificationWorker.cs) |
| MAJ-02 : Placeholders Silently utilisés dans Program.cs | ✅ **Corrigé** — exception explicite si config manquante | [`Program.cs:33`](PersonalGTD.Web/Program.cs) |
| MAJ-05 : Mélange JSInterop + MAUI Storage dans AuthService | ✅ **Corrigé** — passe par `ISessionStorage` | [`AuthService.cs:15`](PersonalGTD.Shared/Services/AuthService.cs) |
| MAJ-06 : `Task.Delay(300)` au démarrage | ✅ **Corrigé** — délai supprimé, timeout 2 s sur l'init | [`AuthService.cs:100`](PersonalGTD.Shared/Services/AuthService.cs) |
| CRIT-01 : Clé Supabase anon en dur | ⚠️ **Partiellement** — fallback codé en dur toujours présent mais surchargé par variable d'environnement | [`SupabaseConfig.cs:12`](PersonalGTD.Shared/SupabaseConfig.cs) |
| MAJ-03 : `ReviewStateService` sans persistance | ❓ **À vérifier** | [`ReviewStateService.cs`](PersonalGTD.Shared/Services/ReviewStateService.cs) |
| MAJ-04 : Double filtrage client + serveur | ❌ **Toujours présent** — `.Where(x => x.OwnerUsername == user)` après `.Filter()` | [`TaskService.cs:22`](PersonalGTD.Shared/Services/TaskService.cs) |

---

## 4. ⚠️ Ce qui manque / points d'attention

### Sécurité
1. **Clé Supabase anon committée** dans [`SupabaseConfig.cs:14`](PersonalGTD.Shared/SupabaseConfig.cs) comme fallback. Elle est visible dans le binaire WASM/APK. → S'assurer que les **RLS Supabase** sont actifs sur les tables `tasks`, `projects`, `contexts` (le filtrage `owner_username` côté client ne protège rien).
2. **`DEMO_MODE` activé en dur** dans [`PersonalGTD.Shared.csproj:7`](PersonalGTD.Shared/PersonalGTD.Shared.csproj) (`<DefineConstants>DEMO_MODE</DefineConstants>`) — les credentials démo sont actifs y compris dans les builds Release Android. → Retirer pour la production ou conditionner par configuration MSBuild.
3. **Emails utilisateurs codés en dur** dans [`AuthService.cs:300`](PersonalGTD.Shared/Services/AuthService.cs) (`MapEmailToUsername`) — mapping fragile.

### Fonctionnel
4. **`NotificationWorker` vidé** : la logique métier (notifications des tâches) a été supprimée (TODO ligne 22). Les rappels de tâches sur Android ne fonctionnent plus.
5. **Pas de base de tests** : aucun projet de test unitaire dans la solution.
6. **Aucune gestion offline / synchronisation** : l'app dépend entièrement du réseau Supabase.

### Hygiène du dépôt
7. **Fichiers de bruit à la racine** : ~15 fichiers `logcat*.txt`, `build_output.txt`, screenshots `*.png`, `app.apk`, `base.apk`, `test.cs`, `` `n ``, `$null`, `$null)`, `MainPage.xaml.hex` — aucun n'est ignoré par [`.gitignore`](.gitignore). → Ajouter des entrées `*.png`, `*.apk`, `logcat*` au `.gitignore` et supprimer ces fichiers du suivi Git.
8. **`publish_output/` commité** avec les APK compilés — alourdit le dépôt.
9. **Fichiers template MAUI inutilisés** : `PersonalGTD.Android/MainPage.xaml`, `App.xaml`, dossiers `Platforms/iOS`, `Platforms/Tizen`, `Platforms/MacCatalyst`, `Platforms/Windows` alors que seul Android est ciblé.

---

## 5. 🚀 Optimisations possibles

### Performance
- **Supprimer le double filtrage** dans [`TaskService.cs`](PersonalGTD.Shared/Services/TaskService.cs), [`ProjectService.cs`](PersonalGTD.Shared/Services/ProjectService.cs), [`ContextService.cs`](PersonalGTD.Shared/Services/ContextService.cs) : garder uniquement `.Filter()` côté PostgREST (RLS en complément).
- **Charger les données une fois par session** : chaque page recharge `projects` + `contexts` + `tasks` dans `OnInitializedAsync`. Un service de cache/mémorisation (ou `IAsyncInitialization`) éviterait les requêtes redondantes à chaque navigation.
- **`AndroidLinkMode=None`** dans [`PersonalGTD.Android.csproj:26`](PersonalGTD.Android/PersonalGTD.Android.csproj) → passer à `Sdk` ou `None` en Release uniquement pour réduire la taille de l'APK.

### Code
- **Centraliser la configuration Supabase** : Web lit `appsettings.json`, Android lit `SupabaseConfig` — unifier via le même mécanisme d'injection de configuration.
- **Remplacer les `Console.WriteLine`** de [`Program.cs`](PersonalGTD.Web/Program.cs) par un logger structuré (invisibles en production WASM).
- **`catch { }` vides** nombreux dans [`AuthService.cs`](PersonalGTD.Shared/Services/AuthService.cs) : au minimum tracer via `ILogger`.
- **Persister l'état de la revue hebdomadaire** ([`ReviewStateService.cs`](PersonalGTD.Shared/Services/ReviewStateService.cs)) via `ISessionStorage` pour ne pas le perdre au rechargement.

### Infrastructure
- Restaurer la logique du `NotificationWorker` (notifications Android) avec filtre `owner_username`, ou retirer le code mort (worker + receiver).
- Ajouter un workflow CI de **build + tests** à chaque push sur `main`.
- Nettoyer le dépôt : `.gitignore` enrichi + suppression des artefacts commités.

---

## 6. 📈 Synthèse

| Aspect | État |
|---|---|
| Fonctionnalité métier GTD | ✅ Complet (Inbox → Next → Done, revue hebdo, projets, contextes, agenda) |
| Multi-plateforme | ✅ Web + Android fonctionnels, CI/CD en place |
| Corrections sécurité (audit août) | 🟡 Majoritairement corrigées, RLS à confirmer côté Supabase |
| Notifications Android | ❌ Logique retirée (TODO en suspend) |
| Tests | ❌ Aucun |
| Hygiène dépôt | 🟡 Beaucoup d'artefacts commités |

**Note actuelle estimée : 7/10** (contre 5.5/10 en août 2026) — les corrections de sécurité majeures ont été appliquées ; les priorités restantes sont la vérification des RLS Supabase, la désactivation de `DEMO_MODE` en production et le nettoyage du dépôt.