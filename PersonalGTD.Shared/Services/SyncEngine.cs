using PersonalGTD.Shared.Models;
using System.Text.Json;

namespace PersonalGTD.Shared.Services;

/// <summary>
/// Sync incrémentale (phase 3) : orchestration cache IndexedDB ↔ Supabase.
///
/// Politique par collection :
///  1. Supabase joignable    → sync incrémentale si la migration
///     <c>sync_updated_at</c> est appliquée (GET filtré updated_at=gt.lastSync),
///     sinon rechargement complet — le cache est alors la copie de travail.
///  2. Supabase hors ligne   → le cache IndexedDB EST la source de vérité
///     instantanée : les écritures locales sont fusionnées dedans
///     (last-write-wins via <see cref="MergeLastWriteWins"/>), donc rien n'est perdu.
///
/// Les suppressions hors ligne sont marquées <c>IsDeleted</c> dans le cache
/// (jamais effacées) : elles sont exclues de l'affichage et le DELETE réel
/// sera rejoué par l'outbox (phase 4).
/// </summary>
public class SyncEngine
{
    private const string SyncMetaKey = "lastSync";

    private readonly Supabase.Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalStore _store;
    private readonly LocalGtdRepository _local;

    public SyncEngine(Supabase.Client supabase, AuthService authService, LocalStore store, LocalGtdRepository local)
    {
        _supabase = supabase;
        _authService = authService;
        _store = store;
        _local = local;
    }

    /// <summary>
    /// Tâches de l'utilisateur courant (RLS = owner_id), hors ligne si nécessaire.
    /// </summary>
    public async Task<List<GtdItem>> GetTasksAsync()
    {
        var userId = _authService.CurrentUserId;
        if (userId == null) return new List<GtdItem>();
#if DEMO_MODE
        // Le compte demo n'a pas de session réelle : pas de cache ni de curseur
        // de sync persistés (règle « données démo non persistées »). TaskService
        // lit la base directement pour la démo — ce chemin n'est jamais atteint.
        if (userId == TaskService.DemoUserId) return new List<GtdItem>();
#endif
        var ns = LocalStore.UserNamespace("tasks", userId);

        try
        {
            var lastSync = await GetLastSyncAsync(ns);
            var lastSyncUtc = lastSync?.ToUniversalTime();
            List<GtdItem> models;
            if (lastSync != null)
            {
                // Sync incrémentale : seules les lignes modifiées depuis lastSync.
                var response = await _supabase.From<GtdItem>()
                    .Where(x => x.UpdatedAt > lastSyncUtc!.Value)
                    .Get();
                models = response.Models;
            }
            else
            {
                // Première sync (ou colonne updated_at absente → erreur PostgREST
                // plus bas) : chargement complet, puis mémorisation du curseur.
                var full = await _supabase.From<GtdItem>().Get();
                models = full.Models;
            }

            var merged = MergeLastWriteWins(
                await _local.LoadTasksAsync(userId.Value),
                models.Where(t => t.OwnerId == userId.Value).ToList());

            await _store.SaveTasksBulkAsync(ns, merged);
            await _store.SetMetaAsync(ns, new SyncMeta { LastSync = DateTime.UtcNow });
            return merged.Where(t => !t.IsDeleted).ToList();
        }
        catch
        {
            // Hors ligne (ou migration non appliquée) : le cacheIndexedDB,
            // enrichi des écritures locales, sert de source de vérité.
            var cached = await _local.LoadTasksAsync(userId.Value);
            return cached.Where(t => !t.IsDeleted).ToList();
        }
    }

    /// <summary>
    /// Projets de l'utilisateur courant (RLS), hors ligne si nécessaire.
    /// </summary>
    public async Task<List<GtdProject>> GetProjectsAsync()
    {
        var userId = _authService.CurrentUserId;
        if (userId == null) return new List<GtdProject>();
#if DEMO_MODE
        // Démo : pas de persistance locale (voir garde GetTasksAsync). ProjectService
        // lit la base directement pour le compte demo.
        if (userId == TaskService.DemoUserId) return new List<GtdProject>();
#endif
        var ns = LocalStore.UserNamespace("projects", userId);

        try
        {
            var lastSync = await GetLastSyncAsync(ns);
            var lastSyncUtc = lastSync?.ToUniversalTime();
            List<GtdProject> models;
            if (lastSync != null)
            {
                var response = await _supabase.From<GtdProject>()
                    .Where(x => x.UpdatedAt > lastSyncUtc!.Value)
                    .Get();
                models = response.Models;
            }
            else
            {
                var full = await _supabase.From<GtdProject>().Get();
                models = full.Models;
            }

            var merged = MergeLastWriteWins(
                await _local.LoadProjectsAsync(userId.Value),
                models.Where(p => p.OwnerId == userId.Value).ToList());

            await _store.SaveProjectsBulkAsync(ns, merged);
            await _store.SetMetaAsync(ns, new SyncMeta { LastSync = DateTime.UtcNow });
            Console.WriteLine($"[SyncEngine] GetProjectsAsync OK — {models.Count} reçues depuis la base, {merged.Count} fusionnées (userId={userId.Value})");
            return merged;
        }
        catch (Exception syncEx)
        {
            // Ne plus avaler l'erreur silencieusement : le « premier passage vide,
            // actualiser nécessaire » vient très probablement d'ici (requête projetée
            // avant l'établissement complet de la session). Trace console + repli cache.
            Console.WriteLine($"[SyncEngine] GetProjectsAsync ÉCHEC ({syncEx.GetType().Name}: {syncEx.Message}) — repli sur le cache local pour userId={userId.Value}");
            var cached = await _local.LoadProjectsAsync(userId.Value);
            return cached;
        }
    }

    /// <summary>
    /// Contextes de l'utilisateur courant (RLS), hors ligne si nécessaire.
    /// </summary>
    public async Task<List<GtdContext>> GetContextsAsync()
    {
        var userId = _authService.CurrentUserId;
        if (userId == null) return new List<GtdContext>();
#if DEMO_MODE
        // Démo : pas de persistance locale (voir garde GetTasksAsync). ContextService
        // lit la base directement pour le compte demo.
        if (userId == TaskService.DemoUserId) return new List<GtdContext>();
#endif
        var ns = LocalStore.UserNamespace("contexts", userId);

        try
        {
            var lastSync = await GetLastSyncAsync(ns);
            var lastSyncUtc = lastSync?.ToUniversalTime();
            List<GtdContext> models;
            if (lastSync != null)
            {
                var response = await _supabase.From<GtdContext>()
                    .Where(x => x.UpdatedAt > lastSyncUtc!.Value)
                    .Get();
                models = response.Models;
            }
            else
            {
                var full = await _supabase.From<GtdContext>().Get();
                models = full.Models;
            }

            var merged = MergeLastWriteWins(
                await _local.LoadContextsAsync(userId.Value),
                models.Where(c => c.OwnerId == userId.Value).ToList());

            await _store.SaveContextsBulkAsync(ns, merged);
            await _store.SetMetaAsync(ns, new SyncMeta { LastSync = DateTime.UtcNow });
            return merged;
        }
        catch
        {
            var cached = await _local.LoadContextsAsync(userId.Value);
            return cached;
        }
    }

    // ---- Helpers -----------------------------------------------------------

    /// <summary>
    /// Méta du namespace : curseur de sync (propriété nommée → compatible
    /// System.Text.Json ; les types anonymes n'acceptent pas de noms calculés).
    /// </summary>
    private sealed class SyncMeta
    {
        public DateTime LastSync { get; set; }
    }

    private async Task<DateTime?> GetLastSyncAsync(string ns)
    {
        try
        {
            var meta = await _store.GetMetaAsync(ns);
            if (meta is null) return null;
            if (meta.Value.ValueKind == System.Text.Json.JsonValueKind.Object
                && meta.Value.TryGetProperty(SyncMetaKey, out var prop)
                && prop.ValueKind == System.Text.Json.JsonValueKind.String
                && DateTime.TryParse(prop.GetString(), out var dt))
            {
                return dt;
            }
            return null;
        }
        catch { return null; }
    }

    /// <summary>
    /// Fusion last-write-wins : pour chaque Id, la version dont l'horodatage
    /// est le plus récent l'emporte (à égalité, la version réseau gagne —
    /// l'écriture locale vient normalement d'un aller-retour réussi).
    /// </summary>
    private static List<T> MergeLastWriteWins<T>(List<T> cached, List<T> incoming)
        where T : class
    {
        var byId = cached.ToDictionary(x => GetId(x));
        foreach (var item in incoming)
        {
            var id = GetId(item);
            if (!byId.TryGetValue(id, out var existing) || IsNewer(item, existing))
            {
                byId[id] = item;
            }
        }
        return byId.Values.ToList();
    }

    private static Guid GetId<T>(T item) =>
        item.GetType().GetProperty("Id")?.GetValue(item) is Guid id ? id : Guid.Empty;

    private static bool IsNewer<T>(T a, T b)
    {
        var propA = typeof(T).GetProperty("UpdatedAt");
        var propB = typeof(T).GetProperty("UpdatedAt");
        if (propA is null || propB is null) return true;
        var da = (DateTime)(propA.GetValue(a) ?? DateTime.MinValue);
        var db = (DateTime)(propB.GetValue(b) ?? DateTime.MinValue);
        return da >= db;
    }
}