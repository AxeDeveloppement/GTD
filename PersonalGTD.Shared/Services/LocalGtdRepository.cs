using PersonalGTD.Shared.Models;

namespace PersonalGTD.Shared.Services;

/// <summary>
/// Repository local-first (phase 2) : cache IndexedDB par utilisateur, alimenté
/// à chaque lecture Supabase réussie. Devient la source de vérité instantanée
/// de l'UI dans les phases 3/4 (sync incrémentale + outbox hors ligne).
/// </summary>
/// <remarks>
/// Volontairement simple : les collections complètes par namespace utilisateur
/// (les jeux GTD tiennent en quelques Ko). Les collections ne sont écrites que
/// lorsque la lecture Supabase a réussi (réponse réseau ou cache SW), jamais
/// avec une dégradation « liste vide », pour ne pas écraser un cache utile.
/// </remarks>
public class LocalGtdRepository
{
    private readonly LocalStore _store;

    public LocalGtdRepository(LocalStore store)
    {
        _store = store;
    }

    public Task SaveTasksAsync(Guid userId, IEnumerable<GtdItem> items) =>
        SaveCollectionAsync("tasks", userId, items);

    public Task<List<GtdItem>> LoadTasksAsync(Guid userId) =>
        LoadCollectionAsync<GtdItem>("tasks", userId);

    public Task SaveProjectsAsync(Guid userId, IEnumerable<GtdProject> projects) =>
        SaveCollectionAsync("projects", userId, projects);

    public Task<List<GtdProject>> LoadProjectsAsync(Guid userId) =>
        LoadCollectionAsync<GtdProject>("projects", userId);

    public Task SaveContextsAsync(Guid userId, IEnumerable<GtdContext> contexts) =>
        SaveCollectionAsync("contexts", userId, contexts);

    public Task<List<GtdContext>> LoadContextsAsync(Guid userId) =>
        LoadCollectionAsync<GtdContext>("contexts", userId);

    /// <summary>
    /// Purge toutes les collections d'un utilisateur (logout / changement de compte).
    /// </summary>
    public async Task ClearUserAsync(Guid userId)
    {
        await _store.ClearNamespaceAsync($"tasks:{userId}");
        await _store.ClearNamespaceAsync($"projects:{userId}");
        await _store.ClearNamespaceAsync($"contexts:{userId}");
    }

    // ---- Opérations unitaires (phase 3 : SyncEngine + suppressions hors ligne)

    /// <summary>Retire une tâche du cache après un DELETE réseau réussi.</summary>
    public Task RemoveTaskAsync(Guid userId, Guid taskId) =>
        _store.RemoveAsync($"tasks:{userId}", taskId);

    /// <summary>
    /// Marque une tâche supprimée HORS LIGNE dans le cache (marqueur IsDeleted,
    /// jamais effacée) : exclue de l'affichage, son DELETE réel sera rejoué par
    /// l'outbox (phase 4). Si la ligne est absente du cache, on la crée (coquille)
    /// pour que la file de replay ait une cible.
    /// </summary>
    public async Task MarkTaskDeletedAsync(Guid userId, Guid taskId)
    {
        var ns = $"tasks:{userId}";
        var items = await _store.GetAllAsync<GtdItem>(ns);
        var item = items.FirstOrDefault(t => t.Id == taskId);
        if (item is null)
        {
            item = new GtdItem { Id = taskId, OwnerId = userId };
        }
        item.IsDeleted = true;
        await _store.SaveAsync(ns, item);
    }

    private async Task SaveCollectionAsync<T>(string collection, Guid userId, IEnumerable<T> items)
    {
        var ns = LocalStore.UserNamespace(collection, userId);
        // Purge puis réécriture : évite les résidus d'éléments supprimés côté serveur.
        await _store.ClearNamespaceAsync(ns);
        foreach (var item in items)
        {
            await _store.SaveAsync(ns, item);
        }
    }

    private async Task<List<T>> LoadCollectionAsync<T>(string collection, Guid userId)
    {
        var ns = LocalStore.UserNamespace(collection, userId);
        var items = await _store.GetAllAsync<T>(ns);
        return items;
    }
}