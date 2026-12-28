using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class TaskService : ITaskService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;

    public TaskService(Client supabase, AuthService authService)
    {
        _supabase = supabase;
        _authService = authService;
    }

    // La protection des données est désormais assurée par la RLS Supabase
    // (politique owner_id = auth.uid()), plus par un filtre côté client.
    // Voir supabase/migrations/001_rls_owner.sql

    public async Task<IEnumerable<GtdItem>> GetItemsAsync()
    {
        if (_authService.CurrentUserId == null) return Enumerable.Empty<GtdItem>();
        var response = await _supabase.From<GtdItem>().Get();
        return response.Models;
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
        item.OwnerId = _authService.CurrentUserId;
        await _supabase.From<GtdItem>().Insert(item);
    }

    public async Task UpdateItemAsync(GtdItem item)
    {
        if (_authService.CurrentUserId == null) return;
        item.OwnerId = _authService.CurrentUserId;
        // La RLS empêche la modification d'une ligne appartenant à un autre utilisateur.
        await _supabase
            .From<GtdItem>()
            .Where(x => x.Id == item.Id)
            .Update(item);
    }

    public async Task DeleteItemAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return;
        await _supabase.From<GtdItem>().Where(x => x.Id == id).Delete();
    }
}
