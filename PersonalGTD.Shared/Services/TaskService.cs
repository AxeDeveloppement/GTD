using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class TaskService : ITaskService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalGtdRepository _local;
    private readonly SyncEngine _sync;
    private readonly ISessionStorage _sessionStorage;

    public TaskService(Client supabase, AuthService authService, LocalGtdRepository local, SyncEngine sync, ISessionStorage sessionStorage)
    {
        _supabase = supabase;
        _authService = authService;
        _local = local;
        _sync = sync;
        _sessionStorage = sessionStorage;
    }

    // La protection des données est désormais assurée par la RLS Supabase
    // (politique owner_id = auth.uid()), plus par un filtre côté client.
    // Voir supabase/migrations/001_rls_owner.sql

#if DEMO_MODE
    // En mode démo, le compte "demo" (GUID fixe) n'existe pas dans auth.users :
    // une politique RLS dédiée ("tasks_demo_read") lui expose uniquement le jeu
    // de données fictives hébergé en base sous cet owner_id (seed : supabase/demo_seed.sql).
    // Aucune donnée réelle n'est visible : les politiques owner_id = auth.uid()
    // exigent un JWT, que le compte demo n'a jamais.
    internal static readonly Guid DemoUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    // Démo « vivante » : les écritures demo (ajout/modification/suppression) sont
    // appliquées dans un cache EN MÉMOIRE fusionné avec la base au read.
    // Le prospect peut interagir pleinement (wizard Inbox, édition d'énergie,
    // changement de statut) sans rien persister côté serveur.
    // Réinitialisé à chaque nouvelle session demo (StartDemoSessionAsync).
    private static List<GtdItem>? _demoOverlay;
    private static HashSet<Guid>? _demoDeletedIds;

    internal static void ResetDemoOverlay()
    {
        _demoOverlay = null;
        _demoDeletedIds = null;
    }

    private static List<GtdItem> DemoOverlay
    {
        get
        {
            _demoOverlay ??= new List<GtdItem>();
            return _demoOverlay;
        }
    }

    /// <summary>Fusion base + overlay démo (l'overlay prime, par Id).</summary>
    private static List<GtdItem> MergeDemo(IEnumerable<GtdItem> baseItems)
    {
        var deleted = _demoDeletedIds ?? new HashSet<Guid>();
        var merged = baseItems.Where(t => !deleted.Contains(t.Id)).ToList();
        foreach (var overlayItem in DemoOverlay)
        {
            if (deleted.Contains(overlayItem.Id)) continue;
            var index = merged.FindIndex(t => t.Id == overlayItem.Id);
            if (index >= 0) merged[index] = overlayItem;
            else merged.Add(overlayItem);
        }
        return merged
            .OrderByDescending(t => t.CreatedAt)
            .ToList();
    }
#endif

    public async Task<IEnumerable<GtdItem>> GetItemsAsync()
    {
        if (_authService.CurrentUserId == null) return Enumerable.Empty<GtdItem>();

#if DEMO_MODE
        // Démo : overlay mémoire fusionné avec la base (comportement phase 2),
        // sans sync ni cache local.
        if (_authService.CurrentUserId == DemoUserId)
        {
            try
            {
                var response = await _supabase.From<GtdItem>().Get();
                return MergeDemo(response.Models
                    .Where(t => t.OwnerId == DemoUserId)
                    .OrderByDescending(t => t.CreatedAt)
                    .ToList());
            }
            catch
            {
                return MergeDemo(Enumerable.Empty<GtdItem>());
            }
        }
#endif

        // Utilisateur réel : SyncEngine (phase 3) — sync incrémentale par
        // updated_at quand la migration est appliquée, cache IndexedDB comme
        // source de vérité hors ligne (écritures locales fusionnées, LWW).
        var items = await _sync.GetTasksAsync();
        return items;
    }

    // ---- Cache local-first (phase 2) --------------------------------------

    private async Task CacheForCurrentUserAsync(IEnumerable<GtdItem> items)
    {
        var userId = _authService.CurrentUserId;
        if (userId == null) return;
#if DEMO_MODE
        // Le compte demo n'a pas de session réelle : pas de cache local.
        if (userId == DemoUserId) return;
#endif
        try { await _local.SaveTasksAsync(userId.Value, items); }
        catch { /* cache best-effort */ }
    }

    public async Task<GtdItem?> GetItemAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return null;
        var response = await _supabase.From<GtdItem>().Where(x => x.Id == id).Get();
        return response.Models.FirstOrDefault();
    }

    public async Task AddItemAsync(GtdItem item)
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        // Démo vivante : insertion dans l'overlay mémoire (la RLS refuserait l'INSERT).
        if (_authService.CurrentUserId == DemoUserId)
        {
            if (item.Id == Guid.Empty) item.Id = Guid.NewGuid();
            item.OwnerId = DemoUserId;
            if (item.CreatedAt == default) item.CreatedAt = DateTime.UtcNow;
            DemoOverlay.Add(item);
            return;
        }
#endif
        item.OwnerId = _authService.CurrentUserId;
        // ⚠️ Le SDK envoie explicitement updated_at avec la valeur du modèle C#
        // (DateTime.MinValue par défaut). Sans trigger BEFORE INSERT côté base,
        // la ligne serait insérée avec updated_at = 0001-01-01 → exclue par la
        // sync incrémentale (WHERE updated_at > lastSync) → invisible sans F5.
        item.UpdatedAt = DateTime.UtcNow;
        await _supabase.From<GtdItem>().Insert(item);
        // Cache local-first : on recharge la collection pour refléter l'ajout.
        await RefreshLocalCacheAsync();
    }

    private async Task RefreshLocalCacheAsync()
    {
        try
        {
            var response = await _supabase.From<GtdItem>().Get();
            await CacheForCurrentUserAsync(response.Models);
        }
        catch { /* hors ligne : l'outbox (phase 4) reprendra la main */ }
    }

    public async Task UpdateItemAsync(GtdItem item)
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        // Démo vivante : mise à jour dans l'overlay (la RLS refuserait l'UPDATE).
        if (_authService.CurrentUserId == DemoUserId)
        {
            if (item.OwnerId == null) item.OwnerId = DemoUserId;
            var index = DemoOverlay.FindIndex(t => t.Id == item.Id);
            if (index >= 0) DemoOverlay[index] = item;
            else DemoOverlay.Add(item);
            return;
        }
#endif
        item.OwnerId = _authService.CurrentUserId;
        // La RLS empêche la modification d'une ligne appartenant à un autre utilisateur.
        await _supabase
            .From<GtdItem>()
            .Where(x => x.Id == item.Id)
            .Update(item);
        await RefreshLocalCacheAsync();
    }

    /// <summary>
    /// Suppression (phase 3) : en ligne, DELETE Supabase puis purge du cache ;
    /// hors ligne, la ligne est marquée IsDeleted dans le cache IndexedDB
    /// (exclue de l'affichage) — le DELETE réel sera rejoué par l'outbox (phase 4).
    /// ⚠️ La ligne doit DISPARAÎTRE de la liste quoi qu'il arrive (retour utilisateur
    /// « la tâche ne se supprime pas ») : l'échec réseau n'est plus avalé, il est
    /// renvoyé à l'appelant pour affichage.
    /// </summary>
    public async Task DeleteItemAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        // Démo vivante : suppression simulée — l'Id est ajouté à un ensemble
        // de suppressions que MergeDemo applique aux données de base ET à l'overlay.
        if (_authService.CurrentUserId == DemoUserId)
        {
            (_demoDeletedIds ??= new HashSet<Guid>()).Add(id);
            DemoOverlay.RemoveAll(t => t.Id == id);
            return;
        }
#endif
        var userId = _authService.CurrentUserId.Value;
        // 1. Purge locale IMMÉDIATE : même si le DELETE réseau échoue, la tâche
        // quitte la liste (avant, un DELETE réseau KO laissait la carte à l'écran).
        await _local.MarkTaskDeletedAsync(userId, id);
        // 2. DELETE serveur. Si la session gotrue est absente, on tente une
        // restauration depuis la persistance (même garde-fou que ProjectService).
        var session = _supabase.Auth.CurrentSession;
        if (session == null)
        {
            var saved = await _sessionStorage.GetItemAsync("supabase_session");
            if (!string.IsNullOrEmpty(saved))
            {
                try
                {
                    var restored = Newtonsoft.Json.JsonConvert.DeserializeObject<Supabase.Gotrue.Session>(saved);
                    if (restored is { AccessToken.Length: > 0, RefreshToken.Length: > 0 })
                    {
                        await _supabase.Auth.SetSession(restored.AccessToken, restored.RefreshToken);
                        session = _supabase.Auth.CurrentSession;
                    }
                }
                catch { /* restauration impossible : le DELETE échouera, message ci-dessous */ }
            }
        }
        try
        {
            await _supabase.From<GtdItem>().Where(x => x.Id == id).Delete();
            await _local.RemoveTaskAsync(userId, id);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[TaskService] DeleteItemAsync ÉCHEC ({ex.GetType().Name}: {ex.Message}) — la tâche est retirée localement ; le DELETE réel sera rejoué (outbox, phase 4).");
            throw new InvalidOperationException("Suppression effectuée localement mais la synchronisation avec le serveur a échoué (session expirée ? connexion ?). Fermez puis rouvrez l'application pour réessayer la synchronisation.");
        }
    }
}
