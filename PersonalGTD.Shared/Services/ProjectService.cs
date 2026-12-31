using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class ProjectService : IProjectService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalGtdRepository _local;
    private readonly SyncEngine _sync;

    public ProjectService(Client supabase, AuthService authService, LocalGtdRepository local, SyncEngine sync)
    {
        _supabase = supabase;
        _authService = authService;
        _local = local;
        _sync = sync;
    }

    // La protection des données est désormais assurée par la RLS Supabase
    // (politique owner_id = auth.uid()), plus par un filtre côté client.
    // Voir supabase/migrations/001_rls_owner.sql

    public async Task<List<GtdProject>> GetProjectsAsync()
    {
        if (_authService.CurrentUserId == null) return new List<GtdProject>();
#if DEMO_MODE
        // Démo : lecture directe de la base (politique RLS dedicated au jeu de
        // données fictif), SANS passage par SyncEngine ni cache local — les
        // données démo ne sont jamais persistées (règle « Essayez sans compte »).
        if (_authService.CurrentUserId == TaskService.DemoUserId)
        {
            try
            {
                var response = await _supabase.From<GtdProject>().Get();
                return response.Models.Where(p => p.OwnerId == TaskService.DemoUserId).ToList();
            }
            catch
            {
                return new List<GtdProject>();
            }
        }
#endif
        // SyncEngine (phase 3) : sync incrémentale par updated_at quand la
        // migration est appliquée, cache IndexedDB comme source de vérité
        // hors ligne (écritures locales fusionnées, last-write-wins).
        return await _sync.GetProjectsAsync();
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
