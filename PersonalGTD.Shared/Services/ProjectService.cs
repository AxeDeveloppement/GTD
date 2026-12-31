using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class ProjectService : IProjectService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalGtdRepository _local;

    public ProjectService(Client supabase, AuthService authService, LocalGtdRepository local)
    {
        _supabase = supabase;
        _authService = authService;
        _local = local;
    }

    // La protection des données est désormais assurée par la RLS Supabase
    // (politique owner_id = auth.uid()), plus par un filtre côté client.
    // Voir supabase/migrations/001_rls_owner.sql

    public async Task<List<GtdProject>> GetProjectsAsync()
    {
        if (_authService.CurrentUserId == null) return new List<GtdProject>();
        try
        {
            var response = await _supabase.From<GtdProject>().Get();
            // Lecture réseau réussie → on alimente le cache local-first (phase 2).
            try { await _local.SaveProjectsAsync(_authService.CurrentUserId.Value, response.Models); }
            catch { }
            return response.Models;
        }
        catch (Exception)
        {
            // Hors ligne : le cache IndexedDB local-first (phase 2) puis le Service
            // Worker (dernière copie des GET) ; à défaut, liste vide plutôt que
            // de propager l'exception (blazor-error-ui).
            try
            {
                var cached = await _local.LoadProjectsAsync(_authService.CurrentUserId.Value);
                if (cached.Count > 0) return cached;
            }
            catch { }
            return new List<GtdProject>();
        }
    }

    public async Task<GtdProject?> GetProjectAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return null;
        var response = await _supabase.From<GtdProject>().Where(x => x.Id == id).Get();
        return response.Models.FirstOrDefault();
    }

    public async Task AddProjectAsync(GtdProject project)
    {
        if (_authService.CurrentUserId == null) return;
        project.OwnerId = _authService.CurrentUserId;
        await _supabase.From<GtdProject>().Insert(project);
        await RefreshLocalCacheAsync();
    }

    public async Task UpdateProjectAsync(GtdProject project)
    {
        if (_authService.CurrentUserId == null) return;
        project.OwnerId = _authService.CurrentUserId;
        // La RLS empêche la modification d'une ligne appartenant à un autre utilisateur.
        await _supabase
            .From<GtdProject>()
            .Where(x => x.Id == project.Id)
            .Update(project);
        await RefreshLocalCacheAsync();
    }

    public async Task DeleteProjectAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return;
        await _supabase.From<GtdProject>().Where(x => x.Id == id).Delete();
        await RefreshLocalCacheAsync();
    }

    // Cache local-first (phase 2) : recharge la collection après chaque écriture
    // réussie. Hors ligne → catch silencieux ; l'outbox (phase 4) prendra le relais.
    private async Task RefreshLocalCacheAsync()
    {
        try
        {
            var response = await _supabase.From<GtdProject>().Get();
            if (_authService.CurrentUserId != null)
                await _local.SaveProjectsAsync(_authService.CurrentUserId.Value, response.Models);
        }
        catch { }
    }
}
