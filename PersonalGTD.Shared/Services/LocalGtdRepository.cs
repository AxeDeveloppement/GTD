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

    // ⚠️ Les accès typés passent par les DTO de cache (TaskCacheDto etc.) :
    // System.Text.Json (JSInterop) ne sait PAS sérialiser un modèle héritier
    // de BaseModel (Dictionary<PrimaryKeyAttribute, object>) — voir LocalStore.

    public async Task SaveTasksAsync(Guid userId, IEnumerable<GtdItem> items) =>
        await _store.SaveTasksDtoAsync(UserNs("tasks", userId),
            items.Select(TaskCacheDto.From).ToList());

    public Task<List<GtdItem>> LoadTasksAsync(Guid userId) =>
        _store.LoadTasksAsModelsAsync(UserNs("tasks", userId));

    public async Task SaveProjectsAsync(Guid userId, IEnumerable<GtdProject> projects) =>
        await _store.SaveProjectsDtoAsync(UserNs("projects", userId),
            projects.Select(ProjectCacheDto.From).ToList());

    public Task<List<GtdProject>> LoadProjectsAsync(Guid userId) =>
        _store.LoadProjectsAsModelsAsync(UserNs("projects", userId));

    public async Task SaveContextsAsync(Guid userId, IEnumerable<GtdContext> contexts) =>
        await _store.SaveContextsDtoAsync(UserNs("contexts", userId),
            contexts.Select(ContextCacheDto.From).ToList());

    public Task<List<GtdContext>> LoadContextsAsync(Guid userId) =>
        _store.LoadContextsAsModelsAsync(UserNs("contexts", userId));

    private static string UserNs(string collection, Guid userId) =>
        LocalStore.UserNamespace(collection, userId);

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

    // ⚠️ Les namespaces doivent être construits via LocalStore.UserNamespace (même
    // helper que SyncEngine) : un prefixe divergent écrivait dans une namespace
    // DIFFERENTE de celle lue par SyncEngine → la suppression effective n'était
    // jamais visible dans l'UI (« la tâche ne se supprime pas »).

    /// <summary>Retire une tâche du cache après un DELETE réseau réussi.</summary>
    public Task RemoveTaskAsync(Guid userId, Guid taskId) =>
        _store.RemoveAsync(LocalStore.UserNamespace("tasks", userId), taskId);

    /// <summary>Retire un projet du cache après un DELETE réseau réussi.</summary>
    public Task RemoveProjectAsync(Guid userId, Guid projectId) =>
        _store.RemoveAsync(LocalStore.UserNamespace("projects", userId), projectId);

    /// <summary>Retire un contexte du cache après un DELETE réseau réussi.</summary>
    public Task RemoveContextAsync(Guid userId, Guid contextId) =>
        _store.RemoveAsync(LocalStore.UserNamespace("contexts", userId), contextId);

    /// <summary>
    /// Marque une tâche supprimée HORS LIGNE dans le cache (marqueur IsDeleted,
    /// jamais effacée) : exclue de l'affichage, son DELETE réel sera rejoué par
    /// l'outbox (phase 4). Si la ligne est absente du cache, on la crée (coquille)
    /// pour que la file de replay ait une cible.
    /// </summary>
    public async Task MarkTaskDeletedAsync(Guid userId, Guid taskId)
    {
        var ns = LocalStore.UserNamespace("tasks", userId);
        var dtos = await _store.LoadTasksDtoAsync(ns);
        var dto = dtos.FirstOrDefault(t => t.Id == taskId);
        if (dto is null)
        {
            dto = new TaskCacheDto { Id = taskId, OwnerId = userId };
        }
        dto.IsDeleted = true;
        // ⚠️ On RÉÉCRIT la collection entière (avec le marqueur), pas une liste
        // d'une ligne — sinon les autres tâches/projets seraient effacés du
        // cache. Le curseur de sync (meta) n'est pas touché par SaveDto.
        await _store.SaveTasksDtoAsync(ns, dtos);
    }

    /// <summary>Marque un projet supprimé dans le cache (coquille IsDeleted si absent).</summary>
    public async Task MarkProjectDeletedAsync(Guid userId, Guid projectId)
    {
        var ns = LocalStore.UserNamespace("projects", userId);
        var dtos = await _store.LoadProjectsDtoAsync(ns);
        var dto = dtos.FirstOrDefault(p => p.Id == projectId);
        if (dto is null)
        {
            dto = new ProjectCacheDto { Id = projectId, OwnerId = userId };
        }
        dto.IsDeleted = true;
        await _store.SaveProjectsDtoAsync(ns, dtos);
    }

    /// <summary>Marque un contexte supprimé dans le cache (coquille IsDeleted si absent).</summary>
    public async Task MarkContextDeletedAsync(Guid userId, Guid contextId)
    {
        var ns = LocalStore.UserNamespace("contexts", userId);
        var dtos = await _store.LoadContextsDtoAsync(ns);
        var dto = dtos.FirstOrDefault(c => c.Id == contextId);
        if (dto is null)
        {
            dto = new ContextCacheDto { Id = contextId, OwnerId = userId };
        }
        dto.IsDeleted = true;
        foreach (var other in dtos) other.IsDeleted = false;
        dto.IsDeleted = true;
        await _store.SaveContextsDtoAsync(ns, dtos);
    }
}