using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class ContextService : IContextService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalGtdRepository _local;
    private readonly SyncEngine _sync;

    public ContextService(Client supabase, AuthService authService, LocalGtdRepository local, SyncEngine sync)
    {
        _supabase = supabase;
        _authService = authService;
        _local = local;
        _sync = sync;
    }

    // La protection des données est désormais assurée par la RLS Supabase
    // (politique owner_id = auth.uid()), plus par un filtre côté client.
    // Voir supabase/migrations/001_rls_owner.sql

    public async Task<List<GtdContext>> GetContextsAsync()
    {
        if (_authService.CurrentUserId == null) return new List<GtdContext>();
#if DEMO_MODE
        // Démo : lecture directe de la base (politique RLS dédiée au jeu de
        // données fictif), SANS passage par SyncEngine ni cache local — les
        // données démo ne sont jamais persistées (règle « Essayez sans compte »).
        if (_authService.CurrentUserId == TaskService.DemoUserId)
        {
            try
            {
                var response = await _supabase.From<GtdContext>().Get();
                return response.Models.Where(c => c.OwnerId == TaskService.DemoUserId).ToList();
            }
            catch
            {
                return new List<GtdContext>();
            }
        }
#endif
        // SyncEngine (phase 3) : sync incrémentale par updated_at quand la
        // migration est appliquée, cache IndexedDB comme source de vérité
        // hors ligne (écritures locales fusionnées, last-write-wins).
        return await _sync.GetContextsAsync();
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
        // ⚠️ Le SDK envoie explicitement updated_at avec la valeur du modèle C#
        // (DateTime.MinValue par défaut). Sans trigger BEFORE INSERT côté base,
        // la ligne serait insérée avec updated_at = 0001-01-01 → exclue par la
        // sync incrémentale (WHERE updated_at > lastSync) → invisible sans F5.
        context.UpdatedAt = DateTime.UtcNow;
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
