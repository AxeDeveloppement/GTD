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

#if DEMO_MODE
    // En mode démo, le compte "demo" (GUID fixe) n'existe pas dans auth.users :
    // une politique RLS dédiée ("tasks_demo_read") lui expose uniquement le jeu
    // de données fictives hébergé en base sous cet owner_id (seed : supabase/demo_seed.sql).
    // Aucune donnée réelle n'est visible : les politiques owner_id = auth.uid()
    // exigent un JWT, que le compte demo n'a jamais.
    internal static readonly Guid DemoUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");
#endif

    public async Task<IEnumerable<GtdItem>> GetItemsAsync()
    {
        if (_authService.CurrentUserId == null) return Enumerable.Empty<GtdItem>();
        // Pas de filtre Where côté client : la RLS (politique owner_id = auth.uid(),
        // plus les politiques *_demo_read pour le compte démo sans JWT) renvoie
        // déjà uniquement les lignes autorisées pour l'utilisateur courant.
        // Le visiteur lambda du WhereExpressionVisitor ne sait pas convertir
        // une constante capturée (DemoUserId) en expression.
        var response = await _supabase.From<GtdItem>().Get();
#if DEMO_MODE
        if (_authService.CurrentUserId == DemoUserId)
        {
            return response.Models
                .Where(t => t.OwnerId == DemoUserId)
                .OrderByDescending(t => t.CreatedAt)
                .ToList();
        }
#endif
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
#if DEMO_MODE
        // Insertion refusée par la RLS pour demo (pas de JWT) : on ignore silencieusement.
        if (_authService.CurrentUserId == DemoUserId) return;
#endif
        item.OwnerId = _authService.CurrentUserId;
        await _supabase.From<GtdItem>().Insert(item);
    }

    public async Task UpdateItemAsync(GtdItem item)
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        if (_authService.CurrentUserId == DemoUserId) return;
#endif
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
#if DEMO_MODE
        if (_authService.CurrentUserId == DemoUserId) return;
#endif
        await _supabase.From<GtdItem>().Where(x => x.Id == id).Delete();
    }
}
