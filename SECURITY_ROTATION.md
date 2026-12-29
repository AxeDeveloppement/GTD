# 🔐 Guide de rotation des secrets — Supabase (projet `jbolffzgbwqystewrxng`)

Ces secrets ont transité par des fichiers de debug / exports locaux pendant les sessions de diagnostic.
Aucun n'est critique **immédiatement** (RLS protège les données), mais une rotation est la bonne pratique.

> ⚠️ Tout se fait dans le dashboard : 👉 https://supabase.com/dashboard/project/jbolffzgbwqystewrxng

---

## 1. Clé `anon` (priorité : moyenne-haute)

La clé anon est publique par conception (embarquée dans le front Web et l'APK), mais elle a été
commitée temporairement dans `appsettings.json` et est dupliquée dans [`SupabaseConfig.cs`](PersonalGTD.Shared/SupabaseConfig.cs).
La rotating rend toute copie ancienne inutile.

1. Dashboard → **Settings (⚙️) → API Keys** (ou *Data API → API Keys* selon la version).
2. Section **Publishable / anon key** → bouton **Rotate key** (ou « Regenerate »).
3. Mettre à jour **immédiatement** après rotation :
   - GitHub : repo `AxeDeveloppement/GTD` → Settings → Secrets and variables → Actions →
     mettre à jour `SUPABASE_KEY` avec la nouvelle clé.
   - Code : remplacer `DefaultAnonKey` dans [`PersonalGTD.Shared/SupabaseConfig.cs`](PersonalGTD.Shared/SupabaseConfig.cs).
   - Local : recopier dans `PersonalGTD.Web/wwwroot/appsettings.json` (fichier local, non commité).
4. Reconnecte-toi (la session JWT existante reste valable jusqu'à expiration, mais les nouvelles
   connexions utiliseront la nouvelle clé).

## 2. Clé `service_role` / JWT secret (priorité : haute si jamais utilisée)

La clé `service_role` **court-circuite la RLS**. Elle ne doit jamais apparaître dans le code.
Si elle a été copiée quelque part pendant un debug, rotates-la.

1. Dashboard → **Settings → Data API** (ou *Configuration*).
2. Section **JWT Settings** → **Generate new JWT secret** / **Rotate service role key** (bouton
   « Reset » selon la version).
3. Vérifie qu'aucun fichier du repo ne contient de `service_role` :
   ```sh
   grep -rn "service_role\|eyJ.*role.*service" --include="*.cs" --include="*.json" . | grep -v node_modules
   ```
4. Les connexions CLI `supabase` utilisent un access token distinct (voir §4) — pas d'effet sur la CLI.

## 3. Mot de passe de la base de données (priorité : moyenne)

1. Dashboard → **Settings → Database**.
2. Section **Database password** → **Reset database password**.
3. Mets à jour tout client connecté directement en Postgres (TablePlus, `psql`, connection pooling).
   La app Blazor/MAUI n'y accède **pas** directement (elle passe par l'API PostgREST + RLS) → aucun impact applicatif.

## 4. Token d'accès CLI `sbp_` (priorité : haute)

Utilisé par `supabase login` / CLI pendant les debugs (`supabase db query --remote`, `config push`).

1. Va sur : 👉 https://supabase.com/dashboard/account/tokens
2. Trouve le token `sbp_...` créé pendant les sessions de debug → **Revoke**.
3. Reconnecte-toi si nécessaire :
   ```sh
   export PATH="$PATH:/home/axel/.npm-global/bin"
   supabase login
   ```

---

## Récapitulatif des ordres de priorité

| # | Secret | Priorité | Où | Impact si non rotated |
|---|---|---|---|---|
| 1 | Token CLI `sbp_` | 🔴 Haute | account/tokens | Accès administration du projet (DB push, migrations) |
| 2 | `service_role` | 🔴 Haute (si exposée) | Settings → Data API | Court-circuite RLS = accès total aux données |
| 3 | `anon` | 🟠 Moyenne-haute | Settings → API Keys | Lecture des seeds demo + écritures encadrées RLS |
| 4 | Mot de passe DB | 🟡 Moyenne | Settings → Database | Accès Postgres direct (non utilisé par l'app) |

> ✅ Une fois les 4 faits, coche les cases correspondantes dans [`JOURNAL_PROJET.md`](JOURNAL_PROJET.md)
> (section « ⚠️ Ce qui manque encore » → « Rotation des secrets exposés pendant les debugs »).