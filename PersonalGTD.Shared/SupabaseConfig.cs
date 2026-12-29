namespace PersonalGTD.Shared;

/// <summary>
/// Configuration Supabase partagée (Web + Android).
///
/// Ordre de résolution : variable d'environnement > valeurs par défaut compilées.
///
/// NOTE SÉCURITÉ : les valeurs par défaut ci-dessous sont la clé ANON de Supabase.
/// Elle est publique par conception (embarquée dans le front Web déployé et dans
/// tout binaire Android distribué) et sa seule protection est la RLS côté base
/// (politiques owner_id = auth.uid() + allowlist). Aucune clé service_role ne
/// doit jamais apparaître ici. Les env vars gardent la main pour surcharger
/// (CI, environnements alternatifs).
/// </summary>
public static class SupabaseConfig
{
    // Valeurs par défaut du projet Supabase "PersonalGTD" (jbolffzgbwqystewrxng).
    // Raison : sur Android les variables d'environnement n'existent pas en
    // runtime — exiger SUPABASE_URL/SUPABASE_KEY faisait échouer l'app ET le
    // NotificationWorker en production (voir JOURNAL_PROJET.md, audit UI 2026-12-29).
    private const string DefaultUrl = "https://jbolffzgbwqystewrxng.supabase.co";
    private const string DefaultAnonKey =
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6Impib2xmZnpnYndxeXN0ZXdyeG5nIiwicm9sZSI6ImFub24iLCJpYXQiOjE3Nzc2Mzk1NzksImV4cCI6MjA5MzIxNTU3OX0.R2bK_kq7YmHLB5HG3Cl2xnuG6hCheXxKqeXoyqIhPbA";

    private static readonly string? _envUrl = Environment.GetEnvironmentVariable("SUPABASE_URL");
    private static readonly string? _envKey = Environment.GetEnvironmentVariable("SUPABASE_KEY");

    public static string Url => !string.IsNullOrWhiteSpace(_envUrl) ? _envUrl : DefaultUrl;

    public static string Key => !string.IsNullOrWhiteSpace(_envKey) ? _envKey : DefaultAnonKey;
}
