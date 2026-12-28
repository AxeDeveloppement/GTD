namespace PersonalGTD.Shared;

public static class SupabaseConfig
{
    private static readonly string? _envUrl = Environment.GetEnvironmentVariable("SUPABASE_URL");
    private static readonly string? _envKey = Environment.GetEnvironmentVariable("SUPABASE_KEY");

    // Sécurité : aucune clé codée en dur. Les valeurs doivent provenir
    // d'une variable d'environnement ou de la configuration de l'hôte.
    public static string Url => _envUrl
        ?? throw new InvalidOperationException(
            "SUPABASE_URL non défini. Configurer la variable d'environnement ou le host (appsettings.json).");

    public static string Key => _envKey
        ?? throw new InvalidOperationException(
            "SUPABASE_KEY non défini. Configurer la variable d'environnement ou le host (appsettings.json).");
}
