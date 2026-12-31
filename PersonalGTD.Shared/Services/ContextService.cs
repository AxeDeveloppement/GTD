using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class ContextService : IContextService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalGtdRepository _local;

    public ContextService(Client supabase, AuthService authService, LocalGtdRepository local)
    {
        _supabase = supabase;
        _authService = authService;
        _local = local;
    }

    // La protection des données est désormais assurée par la RLS Supabase
    // (politique owner_id = auth.uid()), plus par un filtre côté client.
    // Voir supabase/migrations/001_rls_owner.sql

    public async Task<List<GtdContext>> GetContextsAsync()
    {
        if (_authService.CurrentUserId == null) return new List<GtdContext>();
        try
        {
            var response = await _supabase.From<GtdContext>().Get();
            // Lecture réseau réussie → on alimente le cache local-first (phase 2).
            try { await _local.SaveContextsAsync(_authService.CurrentUserId.Value, response.Models); }
            catch { }
            return response.Models;
        }
        catch (Exception)
        {
            // Hors ligne : cache IndexedDB local-first (phase 2), puis SW ;
            // à défaut, liste vide plutôt que de propager l'exception.
            try
            {
                var cached = await _local.LoadContextsAsync(_authService.CurrentUserId.Value);
                if (cached.Count > 0) return cached;
            }
            catch { }
            return new List<GtdContext>();
        }
    }

    public async Task<GtdContext?> GetContextAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return null;
        var response = await _supabase.From<GtdContext>().Where(x => x.Id == id).Get();
        return response.Models.FirstOrDefault();
    }

    public async Task AddContextAsync(GtdContext context)
    {
        if (_authService.CurrentUserId == null) return;
        context.OwnerId = _authService.CurrentUserId;
        await _supabase.From<GtdContext>().Insert(context);
        await RefreshLocalCacheAsync();
    }

    public async Task UpdateContextAsync(GtdContext context)
    {
        if (_authService.CurrentUserId == null) return;
        context.OwnerId = _authService.CurrentUserId;
        // La RLS empêche la modification d'une ligne appartenant à un autre utilisateur.
        await _supabase
            .From<GtdContext>()
            .Where(x => x.Id == context.Id)
            .Update(context);
        await RefreshLocalCacheAsync();
    }

    public async Task DeleteContextAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return;
        await _supabase.From<GtdContext>().Where(x => x.Id == id).Delete();
        await RefreshLocalCacheAsync();
    }

    // Cache local-first (phase 2) : recharge la collection après chaque écriture
    // réussie. Hors ligne → catch silencieux ; l'outbox (phase 4) prendra le relais.
    private async Task RefreshLocalCacheAsync()
    {
        try
        {
            var response = await _supabase.From<GtdContext>().Get();
            if (_authService.CurrentUserId != null)
                await _local.SaveContextsAsync(_authService.CurrentUserId.Value, response.Models);
        }
        catch { }
    }
}
