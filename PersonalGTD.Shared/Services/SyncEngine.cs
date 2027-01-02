using PersonalGTD.Shared.Models;
using System.Text.Json;

// Les DTO de cache (TaskCacheDto/ProjectCacheDto/ContextCacheDto) sont déclarés
// en haut de fichier et sont la SEULE représentation sérialisable des modèles
// GTD pour le cache IndexedDB (System.Text.Json refuse les héritiers de
// BaseModel — voir la doc des DTO).

namespace PersonalGTD.Shared.Services;

/// <summary>
/// DTO de cache sérialisable par System.Text.Json (bridge JSInterop vers
/// IndexedDB). ⚠️ Les modèles GTD héritent de BaseModel dont la propriété
/// PrimaryKey est un Dictionary<PrimaryKeyAttribute, object> : System.Text.Json
/// refuse ce type de clé (DictionaryKeyTypeNotSupported) → chaque écriture au
/// cache levait une exception avalée par LocalStore → le cache IndexedDB
/// n'a JAMAIS été rempli → repli « hors ligne » toujours vide et curseur de
/// sync inutile. Ces DTO plats (proprio-gets/set, même nommage que les
/// modèles) rendent le cache réellement persistant.
/// </summary>
public sealed class TaskCacheDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public GtdStatus Status { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? ContextId { get; set; }
    public int EnergyLevel { get; set; }
    public int EstimatedTimeMinutes { get; set; }
    public DateTime? DueDate { get; set; }
    public string? WaitingFor { get; set; }
    public string Horizon { get; set; } = string.Empty;
    public Guid? OwnerId { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }

    public static TaskCacheDto From(GtdItem t) => new()
    {
        Id = t.Id, Title = t.Title, Note = t.Note, CreatedAt = t.CreatedAt,
        Status = t.Status, ProjectId = t.ProjectId, ContextId = t.ContextId,
        EnergyLevel = t.EnergyLevel, EstimatedTimeMinutes = t.EstimatedTimeMinutes,
        DueDate = t.DueDate, WaitingFor = t.WaitingFor, Horizon = t.Horizon,
        OwnerId = t.OwnerId, UpdatedAt = t.UpdatedAt, IsDeleted = t.IsDeleted
    };

    public GtdItem ToModel() => new()
    {
        Id = Id, Title = Title, Note = Note, CreatedAt = CreatedAt,
        Status = Status, ProjectId = ProjectId, ContextId = ContextId,
        EnergyLevel = EnergyLevel, EstimatedTimeMinutes = EstimatedTimeMinutes,
        DueDate = DueDate, WaitingFor = WaitingFor, Horizon = Horizon,
        OwnerId = OwnerId, UpdatedAt = UpdatedAt, IsDeleted = IsDeleted
    };
}

public sealed class ProjectCacheDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public Guid? OwnerId { get; set; }
    public GtdStatus Status { get; set; }
    public DateTime UpdatedAt { get; set; }
    // Marqueur de suppression locale (voir TaskCacheDto.IsDeleted) : un DELETE
    // projet hors ligne doit disparaître de l'affichage jusqu'au DELETE réel.
    public bool IsDeleted { get; set; }

    public static ProjectCacheDto From(GtdProject p) => new()
    {
        Id = p.Id, Name = p.Name, Description = p.Description, Outcome = p.Outcome,
        Color = p.Color, OwnerId = p.OwnerId, Status = p.Status, UpdatedAt = p.UpdatedAt
    };

    public GtdProject ToModel() => new()
    {
        Id = Id, Name = Name, Description = Description, Outcome = Outcome,
        Color = Color, OwnerId = OwnerId, Status = Status, UpdatedAt = UpdatedAt
    };
}

public sealed class ContextCacheDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public Guid? OwnerId { get; set; }
    public DateTime UpdatedAt { get; set; }
    // Marqueur de suppression locale (voir TaskCacheDto.IsDeleted).
    public bool IsDeleted { get; set; }

    public static ContextCacheDto From(GtdContext c) => new()
    {
        Id = c.Id, Name = c.Name, Color = c.Color, OwnerId = c.OwnerId, UpdatedAt = c.UpdatedAt
    };

    public GtdContext ToModel() => new()
    {
        Id = Id, Name = Name, Color = Color, OwnerId = OwnerId, UpdatedAt = UpdatedAt
    };
}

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
            List<GtdItem> models;
            if (lastSync != null)
            {
                // Sync incrémentale : overlap de 2 min pour tolérer l'écart
                // d'horloge client ↔ serveur (le curseur vient du serveur, les
                // lignes sont écrites par le serveur — le chevauchement évite
                // de manquer une ligne dont updated_at serait légèrement
                // antérieur au curseur).
                var overlap = lastSync.Value.AddSeconds(-OverlapSeconds);
                var response = await _supabase.From<GtdItem>()
                    .Where(x => x.UpdatedAt > overlap)
                    .Get();
                models = response.Models;
                Console.WriteLine($"[SyncEngine] Tâches incrémentales : {models.Count} lignes depuis {overlap:O}");
            }
            else
            {
                // Première sync (ou colonne updated_at absente → erreur PostgREST
                // plus bas) : chargement complet, puis mémorisation du curseur.
                var full = await _supabase.From<GtdItem>().Get();
                models = full.Models;
            }

            var cachedList = await _local.LoadTasksAsync(userId.Value);
            var myRows = models.Where(t => t.OwnerId == userId.Value).ToList();

            // Self-heal : sync incrémentale vide ALORS QUE le cache n'est pas
            // vide = état incohérent probable (poisoning du curseur, écart
            // d'horloge, RLS qui filtrait autre chose avant) → rechargement
            // complet de sécurité. Coût : un GET supplémentaire sur ce cas rare.
            if (myRows.Count == 0 && cachedList.Count > 0)
            {
                Console.WriteLine($"[SyncEngine] Tâches : incrémentale vide mais cache non vide ({cachedList.Count}) → rechargement complet (self-heal)");
                var full = await _supabase.From<GtdItem>().Get();
                myRows = full.Models.Where(t => t.OwnerId == userId.Value).ToList();
            }

            var merged = MergeLastWriteWins(cachedList, myRows);
            var visible = merged.Where(t => !t.IsDeleted).ToList();

            await PersistAsync(ns, visible, "tasks");
            return visible;
        }
        catch (Exception ex)
        {
            // Hors ligne (ou migration non appliquée, session en cours
            // d'établissement…) : le cache IndexedDB, enrichi des écritures
            // locales, sert de source de vérité. Trace visible en console.
            Console.WriteLine($"[SyncEngine] GetTasksAsync ÉCHEC ({ex.GetType().Name}: {ex.Message}) — repli sur le cache local pour userId={userId.Value}");
            var cached = await _local.LoadTasksAsync(userId.Value);
            return cached.Where(t => !t.IsDeleted).ToList();
        }
    }

    /// <summary>
    /// Écrit le cache IndexedDB (DTO plats → System.Text.Json OK) et pose le
    /// curseur de sync dérivé du max(updated_at) REÇU (horloge serveur) avec
    /// un overlap : jamais l'horloge client, qui peut avancer dans le futur
    /// et rendre des lignes définitivement invisibles à la sync incrémentale.
    /// </summary>
    private async Task PersistAsync<T>(string ns, List<T> visible, string collection)
    {
        var maxUpdated = visible.Count > 0
            ? visible.Max(x => GetUpdatedAt(x!)).ToUniversalTime()
            : (DateTime?)null;
        var cursor = maxUpdated != null ? maxUpdated.Value.AddSeconds(-OverlapSeconds) : DateTime.UtcNow;

        switch (collection)
        {
            case "tasks":
                await _store.SaveTasksDtoAsync(ns, visible.Cast<GtdItem>().Select(TaskCacheDto.From).ToList());
                break;
            case "projects":
                await _store.SaveProjectsDtoAsync(ns, visible.Cast<GtdProject>().Select(ProjectCacheDto.From).ToList());
                break;
            case "contexts":
                await _store.SaveContextsDtoAsync(ns, visible.Cast<GtdContext>().Select(ContextCacheDto.From).ToList());
                break;
        }
        await _store.SetMetaAsync(ns, new SyncMeta { LastSync = cursor });
    }

    private static DateTime GetUpdatedAt(object item)
    {
        var value = item.GetType().GetProperty("UpdatedAt")?.GetValue(item);
        return value is DateTime dt ? dt : DateTime.MinValue;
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
            List<GtdProject> models;
            if (lastSync != null)
            {
                // Sync incrémentale avec overlap (voir GetTasksAsync).
                var overlap = lastSync.Value.AddSeconds(-OverlapSeconds);
                var response = await _supabase.From<GtdProject>()
                    .Where(x => x.UpdatedAt > overlap)
                    .Get();
                models = response.Models;
            }
            else
            {
                var full = await _supabase.From<GtdProject>().Get();
                models = full.Models;
            }

            var cachedList = await _local.LoadProjectsAsync(userId.Value);
            var myRows = models.Where(p => p.OwnerId == userId.Value).ToList();

            // Self-heal (voir GetTasksAsync) : incrémentale vide + cache non vide
            // → état incohérent → rechargement complet.
            if (myRows.Count == 0 && cachedList.Count > 0)
            {
                Console.WriteLine($"[SyncEngine] Projets : incrémentale vide mais cache non vide ({cachedList.Count}) → rechargement complet (self-heal)");
                var full = await _supabase.From<GtdProject>().Get();
                myRows = full.Models.Where(p => p.OwnerId == userId.Value).ToList();
            }

            var merged = MergeLastWriteWins(cachedList, myRows);
            var visible = merged.Where(p => !p.IsDeleted).ToList();
            await PersistAsync(ns, merged, "projects");
            Console.WriteLine($"[SyncEngine] GetProjectsAsync OK — {myRows.Count} reçues depuis la base, {visible.Count} fusionnées (userId={userId.Value})");
            return visible;
        }
        catch (Exception syncEx)
        {
            // Ne plus avaler l'erreur silencieusement : le « premier passage vide,
            // actualiser nécessaire » vient très probablement d'ici (requête projetée
            // avant l'établissement complet de la session). Trace console + repli cache.
            Console.WriteLine($"[SyncEngine] GetProjectsAsync ÉCHEC ({syncEx.GetType().Name}: {syncEx.Message}) — repli sur le cache local pour userId={userId.Value}");
            var cached = await _local.LoadProjectsAsync(userId.Value);
            return cached.Where(p => !p.IsDeleted).ToList();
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
            List<GtdContext> models;
            if (lastSync != null)
            {
                // Sync incrémentale avec overlap (voir GetTasksAsync).
                var overlap = lastSync.Value.AddSeconds(-OverlapSeconds);
                var response = await _supabase.From<GtdContext>()
                    .Where(x => x.UpdatedAt > overlap)
                    .Get();
                models = response.Models;
            }
            else
            {
                var full = await _supabase.From<GtdContext>().Get();
                models = full.Models;
            }

            var cachedList = await _local.LoadContextsAsync(userId.Value);
            var myRows = models.Where(c => c.OwnerId == userId.Value).ToList();

            // Self-heal (voir GetTasksAsync).
            if (myRows.Count == 0 && cachedList.Count > 0)
            {
                Console.WriteLine($"[SyncEngine] Contextes : incrémentale vide mais cache non vide ({cachedList.Count}) → rechargement complet (self-heal)");
                var full = await _supabase.From<GtdContext>().Get();
                myRows = full.Models.Where(c => c.OwnerId == userId.Value).ToList();
            }

            var merged = MergeLastWriteWins(cachedList, myRows);
            var visible = merged.Where(c => !c.IsDeleted).ToList();
            await PersistAsync(ns, merged, "contexts");
            return visible;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SyncEngine] GetContextsAsync ÉCHEC ({ex.GetType().Name}: {ex.Message}) — repli sur le cache local pour userId={userId.Value}");
            var cached = await _local.LoadContextsAsync(userId.Value);
            return cached.Where(c => !c.IsDeleted).ToList();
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

    /// <summary>
    /// Chevauchement appliqué aux bornes de sync (overlap soustrait du curseur
    /// ET du curseur lu) : tolère les écarts d'horloge et les écritures dont
    /// updated_at serait légèrement antérieur au curseur. LWW déduplique.
    /// </summary>
    private const int OverlapSeconds = 120;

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
        item is null ? Guid.Empty
            : item.GetType().GetProperty("Id")?.GetValue(item) is Guid id ? id : Guid.Empty;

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