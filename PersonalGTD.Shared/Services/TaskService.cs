using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class TaskService : ITaskService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalGtdRepository _local;

    public TaskService(Client supabase, AuthService authService, LocalGtdRepository local)
    {
        _supabase = supabase;
        _authService = authService;
        _local = local;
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
        // Pas de filtre Where côté client : la RLS (politique owner_id = auth.uid(),
        // plus les politiques *_demo_read pour le compte démo sans JWT) renvoie
        // déjà uniquement les lignes autorisées pour l'utilisateur courant.
        // Le visiteur lambda du WhereExpressionVisitor ne sait pas convertir
        // une constante capturée (DemoUserId) en expression.
        try
        {
            var response = await _supabase.From<GtdItem>().Get();
            // Lecture réseau réussie → on alimente le cache local-first (phase 2).
            await CacheForCurrentUserAsync(response.Models);
#if DEMO_MODE
            if (_authService.CurrentUserId == DemoUserId)
            {
                return MergeDemo(response.Models
                    .Where(t => t.OwnerId == DemoUserId)
                    .OrderByDescending(t => t.CreatedAt)
                    .ToList());
            }
#endif
            return response.Models;
        }
        catch (Exception)
        {
            // Hors ligne : le cache IndexedDB local-first sert les données déjà
            // vues (et le SW la dernière copie des GET) ; à défaut, dégradation
            // en liste vide plutôt que de propager l'exception (blazor-error-ui).
            var cached = await LoadFromLocalAsync();
            if (cached.Count > 0) return cached;
            return Enumerable.Empty<GtdItem>();
        }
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

    private async Task<List<GtdItem>> LoadFromLocalAsync()
    {
        var userId = _authService.CurrentUserId;
        if (userId == null) return new List<GtdItem>();
        try { return await _local.LoadTasksAsync(userId.Value); }
        catch { return new List<GtdItem>(); }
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
        await _supabase.From<GtdItem>().Where(x => x.Id == id).Delete();
        await RefreshLocalCacheAsync();
    }
}
