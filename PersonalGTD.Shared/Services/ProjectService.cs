using PersonalGTD.Shared.Models;
using Supabase;

namespace PersonalGTD.Shared.Services;

public class ProjectService : IProjectService
{
    private readonly Client _supabase;
    private readonly AuthService _authService;
    private readonly LocalGtdRepository _local;
    private readonly SyncEngine _sync;
    private readonly ISessionStorage _sessionStorage;

    public ProjectService(Client supabase, AuthService authService, LocalGtdRepository local, SyncEngine sync, ISessionStorage sessionStorage)
    {
        _supabase = supabase;
        _authService = authService;
        _local = local;
        _sync = sync;
        _sessionStorage = sessionStorage;
    }

#if DEMO_MODE
    // Démo « vivante » pour les PROJETS : le compte demo (GUID fixe) n'a pas de
    // session réelle → la RLS refuse tout INSERT. Les projets ajoutés/édités en
    // démo vivent dans cet overlay EN MÉMOIRE, fusionné avec la base au read
    // (GetProjectsAsync), comme le fait TaskService pour les tâches.
    // Réinitialisé à chaque nouvelle session demo (StartDemoSessionAsync).
    private static Dictionary<Guid, GtdProject>? _projectOverlay;
    private static HashSet<Guid>? _projectDeletedIds;

    internal static Dictionary<Guid, GtdProject> ProjectOverlay
    {
        get
        {
            _projectOverlay ??= new Dictionary<Guid, GtdProject>();
            return _projectOverlay;
        }
    }

    internal static void ResetProjectOverlay()
    {
        _projectOverlay = null;
        _projectDeletedIds = null;
    }

    internal static HashSet<Guid> ProjectDeletedIds
    {
        get
        {
            _projectDeletedIds ??= new HashSet<Guid>();
            return _projectDeletedIds;
        }
    }
#endif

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
            List<GtdProject> baseItems = new();
            try
            {
                var response = await _supabase.From<GtdProject>().Get();
                baseItems = response.Models.Where(p => p.OwnerId == TaskService.DemoUserId).ToList();
            }
            catch { /* hors ligne : on ne perd pas l'overlay */ }
            // ⚠️ Fusion overlay : AddProjectAsync/Update/Delete en démo écrivent
            // dans l'overlay mémoire (RLS refusant l'INSERT anon). Sans cette
            // fusion, un projet ajouté en démo disparaissait de la liste après
            // SaveProject() (le GET base ne le contient pas).
            var deleted = ProjectDeletedIds;
            var merged = baseItems.Where(p => !deleted.Contains(p.Id)).ToList();
            foreach (var overlayProject in ProjectOverlay)
            {
                if (deleted.Contains(overlayProject.Key)) continue;
                var index = merged.FindIndex(p => p.Id == overlayProject.Key);
                if (index >= 0) merged[index] = overlayProject.Value;
                else merged.Add(overlayProject.Value);
            }
            return merged;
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
#if DEMO_MODE
        // Démo vivante : insertion dans l'overlay mémoire (la RLS refuserait
        // l'INSERT avec la clé anon — le GET de lecture fusionne l'overlay).
        if (_authService.CurrentUserId == TaskService.DemoUserId)
        {
            if (project.Id == Guid.Empty) project.Id = Guid.NewGuid();
            project.OwnerId = TaskService.DemoUserId;
            project.UpdatedAt = DateTime.UtcNow;
            ProjectOverlay[project.Id] = project;
            ProjectDeletedIds.Remove(project.Id);
            return;
        }
#endif
        project.OwnerId = _authService.CurrentUserId;
        // ⚠️ Le SDK envoie explicitement updated_at avec la valeur du modèle C#
        // (DateTime.MinValue par défaut). Sans trigger BEFORE INSERT côté base,
        // la ligne est insérée avec updated_at = 0001-01-01 → exclue par la
        // sync incrémentale (WHERE updated_at > lastSync) → invisible sans F5.
        project.UpdatedAt = DateTime.UtcNow;
        // Ligne de traçabilité : si l'INSERT échoue, le message brut PostgREST
        // seul ne permet pas de savoir QUEL owner_id a été envoyé ni la
        // structure du payload. On dumpe owner_id + session + payload avant
        // l'appel (visible dans la console du navigateur, aucun secret).
        // ⚠️ Le payload est dumpé via Newtonsoft.Json (sérialiseur natif du SDK) :
        // System.Text.Json ne sait PAS sérialiser les dictionnaires dont la clé
        // n'est pas string (ici PrimaryKeyAttribute → bool → …), ce qui faisait
        // planter le log lui-même (DictionaryKeyTypeNotSupported) avant l'INSERT.
        Console.WriteLine($"[ProjectService] AddProjectAsync — OwnerId={project.OwnerId} CurrentUserId={_authService.CurrentUserId} session={(sessionIsPresent() ? "présente" : "NULL")} payload={Newtonsoft.Json.JsonConvert.SerializeObject(project)}");
        // 🛡️ Garde-fou session (cause du 401 sur POST) : en mode démo ou si la
        // session gotrue a expiré sans qu'on s'en aperçoive, CurrentSession est
        // NULL et le SDK envoie la clé ANON en Authorization → PostgREST répond
        // 401. On tente d'abord une restauration depuis le localStorage
        // (la session y est persistée par le SDK), on n'écrit en base que si une
        // vraie session utilisateur est présente.
        var session = await EnsureSessionAsync();
        if (session == null)
        {
            Console.WriteLine("[ProjectService] AddProjectAsync ABORT — aucune session utilisateur (session gotrue NULL). Reconnexion requise.");
            throw new InvalidOperationException("Session expirée ou absente — reconnectez-vous avant d'enregistrer.");
        }
        try
        {
            await _supabase.From<GtdProject>().Insert(project);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ProjectService] AddProjectAsync ÉCHEC — {ex.GetType().Name}: {ex.Message}");
            throw;
        }
        await RefreshLocalCacheAsync();
    }

    private bool sessionIsPresent()
    {
        try { return _supabase.Auth.CurrentSession != null; }
        catch { return false; }
    }

    // Restaure la session gotrue depuis la persistance si CurrentSession est
    // NULL (ex : CurrentSession non encore chargée despite InitializeAsync, ou
    // session en mémoire perdue). Le SDK (gotrue-csharp 6.0.3) n'expose pas de
    // GetSessionAsync : on relit la session persistée par AuthService et on la
    // réinjecte via SetSession (exige accessToken ET refreshToken non vides).
    private async Task<Supabase.Gotrue.Session?> EnsureSessionAsync()
    {
        try
        {
            var current = _supabase.Auth.CurrentSession;
            if (current != null) return current;

            var saved = await _sessionStorage.GetItemAsync("supabase_session");
            if (string.IsNullOrEmpty(saved))
            {
                Console.WriteLine("[ProjectService] EnsureSessionAsync — CurrentSession NULL et aucune session persistée.");
                return null;
            }

            var session = Newtonsoft.Json.JsonConvert.DeserializeObject<Supabase.Gotrue.Session>(saved);
            if (session == null || string.IsNullOrEmpty(session.AccessToken) || string.IsNullOrEmpty(session.RefreshToken))
            {
                Console.WriteLine("[ProjectService] EnsureSessionAsync — session persistée incomplète, restauration impossible.");
                return null;
            }

            await _supabase.Auth.SetSession(session.AccessToken, session.RefreshToken);
            var restored = _supabase.Auth.CurrentSession;
            Console.WriteLine($"[ProjectService] EnsureSessionAsync — CurrentSession était NULL, session restaurée depuis la persistance : {(restored != null ? "OK" : "ÉCHEC")}");
            return restored;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ProjectService] EnsureSessionAsync ÉCHEC — {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    public async Task UpdateProjectAsync(GtdProject project)
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        // Démo : mise à jour de l'overlay (ou création si le projet vient du
        // seed et qu'il n'a jamais été modifié en mémoire).
        if (_authService.CurrentUserId == TaskService.DemoUserId)
        {
            project.UpdatedAt = DateTime.UtcNow;
            ProjectOverlay[project.Id] = project;
            return;
        }
#endif
        project.OwnerId = _authService.CurrentUserId;
        // La RLS empêche la modification d'une ligne appartenant à un autre utilisateur.
        await _supabase
            .From<GtdProject>()
            .Where(x => x.Id == project.Id)
            .Update(project);
        await RefreshLocalCacheAsync();
    }

    /// <summary>
    /// Suppression d'un projet. ⚠️ Retour utilisateur « le projet ne se supprime
    /// pas » : avant, l'échec réseau était AVALÉ (aucun retour, projet toujours
    /// affiché) et un DELETE silencieux (0 ligne, ex. ligne appartenant à un autre
    /// owner_id — contamination historique / réassignation non exécutée) passait
    /// pour un succès. Désormais : purge locale immédiate, vérification du nombre
    /// de lignes supprimées, et exception explicite en cas d'échec.
    /// </summary>
    public async Task DeleteProjectAsync(Guid id)
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        // Démo : suppression via marqueur dans l'overlay (le merge filtre les
        // Id présents dans ProjectDeletedIds).
        if (_authService.CurrentUserId == TaskService.DemoUserId)
        {
            ProjectOverlay.Remove(id);
            ProjectDeletedIds.Add(id);
            return;
        }
#endif
        var userId = _authService.CurrentUserId.Value;
        // 1. Purge locale IMMÉDIATE : le projet quitte la liste quoi qu'il arrive.
        await _local.MarkProjectDeletedAsync(userId, id);
        // 2. Restauration de session si besoin (même garde-fou qu'AddProjectAsync).
        var session = await EnsureSessionAsync();
        if (session == null)
        {
            Console.WriteLine("[ProjectService] DeleteProjectAsync ABORT — aucune session utilisateur, la ligne restera côté serveur.");
            throw new InvalidOperationException("Suppression effectuée localement mais la session a expiré — reconnectez-vous, puis la synchronisation rejouera la suppression.");
        }
        // 3. DELETE serveur. ⚠️ PostgREST répond 204 même si 0 ligne n'a été
        // touchée (RLS qui filtre la ligne) : on revérifie par un GET que la
        // ligne a bien disparu, sinon la trace console explique la cause
        // probable (owner_id ≠ utilisateur courant — réassignation non exécutée
        // ou contamination historique).
        try
        {
            await _supabase.From<GtdProject>().Where(x => x.Id == id).Delete();
            var still = await _supabase.From<GtdProject>().Where(x => x.Id == id).Get();
            if (still.Models.Count > 0)
            {
                Console.WriteLine($"[ProjectService] DeleteProjectAsync — la projet {id} est TOUJOURS présent après DELETE : RLS (owner_id ≠ utilisateur courant) ou contamination d'historique. À corriger côté base.");
            }
            else
            {
                await _local.RemoveProjectAsync(userId, id);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ProjectService] DeleteProjectAsync ÉCHEC — {ex.GetType().Name}: {ex.Message}");
            throw new InvalidOperationException("Suppression effectuée localement mais la synchronisation avec le serveur a échoué. Fermez puis rouvrez l'application pour réessayer la synchronisation.");
        }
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
