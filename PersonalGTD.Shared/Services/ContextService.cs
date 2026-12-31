using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class ContextService : IContextService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;

    public ContextService(Client supabase, AuthService authService)
    {
        _supabase = supabase;
        _authService = authService;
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
            return response.Models;
        }
        catch (Exception)
        {
            // Hors ligne : le SW sert la dernière copie des GET déjà vus ; en son
            // absence on dégrade en liste vide plutôt que de propager l'exception.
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
    }

    public async Task DeleteContextAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return;
        await _supabase.From<GtdContext>().Where(x => x.Id == id).Delete();
    }
}
