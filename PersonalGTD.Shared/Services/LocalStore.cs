using Microsoft.JSInterop;
using PersonalGTD.Shared.Models;
using System.Text.Json;

namespace PersonalGTD.Shared.Services;

/// <summary>
/// Cache local-first (phase 2) : pont vers IndexedDB via <c>local-store.js</c>
/// (window.__gtdLocalStore). Chaque collection GTD occupe un « namespace »
/// (tasks / projects / contexts) préfixé par l'utilisateur courant, afin
/// qu'un changement de compte ne lise jamais les données d'un autre.
/// </summary>
/// <remarks>
/// Le JS avale toutes ses erreurs et renvoie vide/null : ce service ne doit
/// jamais propager d'exception — un cache indisponible équivaut à un cache vide.
/// </remarks>
public class LocalStore
{
    private readonly IJSRuntime _js;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public LocalStore(IJSRuntime js)
    {
        _js = js;
    }

    /// <summary>
    /// True si IndexedDB est joignable (Web) ; false sur Android WebView,
    /// où le script n'est pas chargé → les services locaux dégradent
    /// silencieusement vers le comportement réseau seul.
    /// </summary>
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            return await _js.InvokeAsync<bool>("__gtdLocalStore.put", "__probe__", "probe", 1);
        }
        catch { return false; }
    }

    public async Task SaveAsync<T>(string ns, T value)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, KeyOf(value), value);
        }
        catch { /* cache best-effort */ }
    }

    public async Task<List<T>> GetAllAsync<T>(string ns)
    {
        try
        {
            var values = await _js.InvokeAsync<List<T>>("__gtdLocalStore.getAll", ns);
            return values ?? new List<T>();
        }
        catch { return new List<T>(); }
    }

    public async Task RemoveAsync(string ns, Guid id)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.remove", ns, id.ToString());
        }
        catch { }
    }

    /// <summary>
    /// Méta du namespace (objet libre — ex. { lastSync } pour la phase 3).
    /// </summary>
    public async Task<JsonElement?> GetMetaAsync(string ns)
    {
        try
        {
            return await _js.InvokeAsync<JsonElement?>("__gtdLocalStore.getMeta", ns);
        }
        catch { return null; }
    }

    public async Task SetMetaAsync(string ns, object meta)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.setMeta", ns, meta);
        }
        catch { }
    }

    public async Task ClearNamespaceAsync(string ns)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.clearNamespace", ns);
        }
        catch { }
    }

    // Clé de stockage = Id (Guid). Les modèles GTD partagent cette propriété.
    private static string KeyOf<T>(T value)
    {
        var prop = typeof(T).GetProperty("Id");
        return prop?.GetValue(value) is Guid id ? id.ToString() : Guid.NewGuid().ToString();
    }

    // ---- Accès DTO de cache (System.Text.Json-safe) -------------------------
    // ⚠️ Les modèles GtdItem/GtdProject/GtdContext héritent de BaseModel dont la
    // propriété PrimaryKey est un Dictionary<PrimaryKeyAttribute, object> :
    // System.Text.Json (utilisé par JSInterop) refuse de sérialiser un tel type
    // de clé → chaque put levait une exception avalée ici → le cache IndexedDB
    // n'a JAMAIS été rempli (repli « hors ligne » toujours vide). Le cache
    // passe donc par les DTO plats TaskCacheDto/ProjectCacheDto/ContextCacheDto.
    // Les DTO sont internal au namespace PersonalGTD.Shared.Services ; les
    // sérialisations explicites ci-dessous évitent toute dépendance générique.

    public async Task SaveTasksDtoAsync(string ns, List<TaskCacheDto> items)
    {
        foreach (var dto in items)
        {
            try { await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, dto.Id.ToString(), JsonSerializer.Serialize(dto, typeof(TaskCacheDto), JsonOptions)); }
            catch { }
        }
    }

    public async Task<List<TaskCacheDto>> LoadTasksDtoAsync(string ns)
    {
        try
        {
            var raw = await _js.InvokeAsync<List<string>>("__gtdLocalStore.getAll", ns);
            return (raw ?? new List<string>())
                .Select(s => JsonSerializer.Deserialize<TaskCacheDto>(s, JsonOptions))
                .Where(d => d != null).Select(d => d!).ToList();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[LocalStore] LoadTasksDtoAsync ÉCHEC pour {ns} ({ex.GetType().Name}: {ex.Message})");
            return new List<TaskCacheDto>();
        }
    }

    public async Task<List<GtdItem>> LoadTasksAsModelsAsync(string ns)
    {
        var dtos = await LoadTasksDtoAsync(ns);
        return dtos.Select(d => d.ToModel()).ToList();
    }

    public async Task SaveProjectsDtoAsync(string ns, List<ProjectCacheDto> items)
    {
        foreach (var dto in items)
        {
            try { await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, dto.Id.ToString(), JsonSerializer.Serialize(dto, typeof(ProjectCacheDto), JsonOptions)); }
            catch { }
        }
    }

    public async Task<List<ProjectCacheDto>> LoadProjectsDtoAsync(string ns)
    {
        try
        {
            var raw = await _js.InvokeAsync<List<string>>("__gtdLocalStore.getAll", ns);
            return (raw ?? new List<string>())
                .Select(s => JsonSerializer.Deserialize<ProjectCacheDto>(s, JsonOptions))
                .Where(d => d != null).Select(d => d!).ToList();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[LocalStore] LoadProjectsDtoAsync ÉCHEC pour {ns} ({ex.GetType().Name}: {ex.Message})");
            return new List<ProjectCacheDto>();
        }
    }

    public async Task<List<GtdProject>> LoadProjectsAsModelsAsync(string ns)
    {
        var dtos = await LoadProjectsDtoAsync(ns);
        return dtos.Select(d => d.ToModel()).ToList();
    }

    public async Task SaveContextsDtoAsync(string ns, List<ContextCacheDto> items)
    {
        foreach (var dto in items)
        {
            try { await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, dto.Id.ToString(), JsonSerializer.Serialize(dto, typeof(ContextCacheDto), JsonOptions)); }
            catch { }
        }
    }

    public async Task<List<ContextCacheDto>> LoadContextsDtoAsync(string ns)
    {
        try
        {
            var raw = await _js.InvokeAsync<List<string>>("__gtdLocalStore.getAll", ns);
            return (raw ?? new List<string>())
                .Select(s => JsonSerializer.Deserialize<ContextCacheDto>(s, JsonOptions))
                .Where(d => d != null).Select(d => d!).ToList();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[LocalStore] LoadContextsDtoAsync ÉCHEC pour {ns} ({ex.GetType().Name}: {ex.Message})");
            return new List<ContextCacheDto>();
        }
    }

    public async Task<List<GtdContext>> LoadContextsAsModelsAsync(string ns)
    {
        var dtos = await LoadContextsDtoAsync(ns);
        return dtos.Select(d => d.ToModel()).ToList();
    }

    /// <summary>
    /// Préfixe un namespace par l'utilisateur : « tasks:{userId} ».
    /// </summary>
    public static string UserNamespace(string collection, Guid? userId) =>
        $"{collection}:{userId?.ToString() ?? "anon"}";

    // ---- Accès typés collections (phase 3 : SyncEngine) -------------------
    // Le repository (phase 2) purge le namespace avant réécriture ; le SyncEngine
    // a besoin d'un upsert unitaire pour fusionner les écritures locales hors
    // ligne avec les lignes réseau sans perte.

    public async Task SaveTaskAsync(string ns, GtdItem item)
    {
        try { await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, item.Id.ToString(), item); }
        catch { }
    }

    public async Task SaveTasksBulkAsync(string ns, IEnumerable<GtdItem> items)
    {
        foreach (var item in items) await SaveTaskAsync(ns, item);
    }

    public Task<List<GtdItem>> LoadTasksAsync(string ns) => GetAllAsync<GtdItem>(ns);

    public async Task SaveProjectAsync(string ns, GtdProject project)
    {
        try { await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, project.Id.ToString(), project); }
        catch { }
    }

    public async Task SaveProjectsBulkAsync(string ns, IEnumerable<GtdProject> projects)
    {
        foreach (var project in projects) await SaveProjectAsync(ns, project);
    }

    public Task<List<GtdProject>> LoadProjectsAsync(string ns) => GetAllAsync<GtdProject>(ns);

    public async Task SaveContextAsync(string ns, GtdContext context)
    {
        try { await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, context.Id.ToString(), context); }
        catch { }
    }

    public async Task SaveContextsBulkAsync(string ns, IEnumerable<GtdContext> contexts)
    {
        foreach (var context in contexts) await SaveContextAsync(ns, context);
    }

    public Task<List<GtdContext>> LoadContextsAsync(string ns) => GetAllAsync<GtdContext>(ns);
}