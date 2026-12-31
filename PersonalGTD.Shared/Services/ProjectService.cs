using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class ProjectService : IProjectService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;

    public ProjectService(Client supabase, AuthService authService)
    {
        _supabase = supabase;
        _authService = authService;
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
            return response.Models;
        }
        catch (Exception)
        {
            // Hors ligne : le Service Worker sert la dernière copie des GET déjà vus ;
            // si elle est absente (1re visite hors ligne), on dégrade en liste vide
            // plutôt que de propager l'exception (blazor-error-ui).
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
    }

    public async Task DeleteProjectAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return;
        await _supabase.From<GtdProject>().Where(x => x.Id == id).Delete();
    }
}
