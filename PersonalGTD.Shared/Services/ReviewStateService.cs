namespace PersonalGTD.Shared.Services;

/// <summary>
/// GTD : état de la revue hebdomadaire, persisté côté serveur (table review_state,
/// une ligne par utilisateur, RLS owner_id = auth.uid()). Remplace la persistance
/// localStorage/MAUI d'origine (audit MAJ-03).
/// Migration : supabase/migrations/20261229030000_review_state.sql
/// </summary>
public class ReviewStateService
{
    private readonly Supabase.Client _supabase;
    private readonly AuthService _authService;

    // Cache mémoire de la ligne serveur (evite un aller-retour a chaque Tick/UI).
    private Models.ReviewStateRow? _state;

    public ReviewStateService(Supabase.Client supabase, AuthService authService)
    {
        _supabase = supabase;
        _authService = authService;
    }

    public event Action? OnStateChanged;
    public event Action? OnAutoReset;

    /// <summary>
    /// Returns the most recent Friday at 16:00 that has already passed.
    /// </summary>
    public static DateTime GetLastReviewTrigger()
    {
        var now = DateTime.Now;
        
        // How many days ago was last Friday?
        int daysToFriday = ((int)now.DayOfWeek - (int)DayOfWeek.Friday + 7) % 7;
        var lastFriday = now.Date.AddDays(-daysToFriday);
        var lastTrigger = lastFriday.AddHours(16);
        
        // If today is Friday but before 16:00, go back to the previous Friday
        if (lastTrigger > now)
            lastTrigger = lastTrigger.AddDays(-7);
        
        return lastTrigger;
    }

    /// <summary>
    /// Lundi de la semaine en cours (semaine ISO). Sert de cle de "semaine de revue" :
    /// toute ligne review_state dont week_start < lundi courant est consideree caduque.
    /// </summary>
    public static DateTime GetCurrentWeekStart()
    {
        var today = DateTime.Today;
        int daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
        return today.AddDays(-daysSinceMonday);
    }

#if DEMO_MODE
    // En mode demo, l'etat de revue vit en cache memoire (le compte demo n'a
    // pas de JWT : la RLS autorise la lecture mais pas l'ecriture).
    private Models.ReviewStateRow? _demoState;
#endif

    public bool IsReviewDoneThisWeek =>
#if DEMO_MODE
        _authService.CurrentUserId == DemoUserId
            ? _demoState?.DoneAt != null
            : _state?.DoneAt != null;
#else
        _state?.DoneAt != null;
#endif

    /// <summary>Etapes cochees (ordre de l'UI), telechargees depuis le serveur.</summary>
    public bool[] StepsDone =>
#if DEMO_MODE
        _authService.CurrentUserId == DemoUserId
            ? _demoState?.StepsDone ?? Array.Empty<bool>()
            : _state?.StepsDone ?? Array.Empty<bool>();
#else
        _state?.StepsDone ?? Array.Empty<bool>();
#endif

    /// <summary>
    /// Charge l'etat serveur pour l'utilisateur courant. Auto-reset si la ligne
    /// appartient a une semaine precedente (week_start < lundi courant).
    /// </summary>
    public async Task LoadAsync()
    {
        _state = null;
        if (_authService.CurrentUserId == null) return;

        try
        {
            // Pas de Where sur une constante capturee (bug WhereExpressionVisitor) :
            // la RLS renvoie deja uniquement la ligne de l'utilisateur courant.
            var response = await _supabase.From<Models.ReviewStateRow>().Get();
            _state = response.Models.FirstOrDefault();

            // Auto-reset : la ligne concerne une semaine precedente.
            if (_state != null && _state.WeekStart.Date < GetCurrentWeekStart().Date)
            {
                _state.DoneAt = null;
                _state.StepsDone = Array.Empty<bool>();
                _state.WeekStart = GetCurrentWeekStart();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ReviewStateService] LoadAsync error (ignored): {ex.Message}");
            _state = null;
        }
    }

    /// <summary>Marque la revue comme faite cette semaine (upsert serveur + cache).</summary>
    public async Task MarkReviewDoneAsync()
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        if (_authService.CurrentUserId == DemoUserId)
        {
            _demoState ??= new Models.ReviewStateRow { OwnerId = DemoUserId };
            _demoState.DoneAt = DateTime.UtcNow;
            _demoState.WeekStart = GetCurrentWeekStart();
            OnStateChanged?.Invoke();
            return;
        }
#endif
        _state ??= new Models.ReviewStateRow { OwnerId = _authService.CurrentUserId.Value };
        _state.OwnerId = _authService.CurrentUserId.Value;
        _state.DoneAt = DateTime.UtcNow;
        _state.WeekStart = GetCurrentWeekStart();
        await UpsertAsync();
        OnStateChanged?.Invoke();
    }

    /// <summary>Reinitialise la revue (efface done_at + etapes) cote serveur.</summary>
    public async Task ResetReviewAsync()
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        if (_authService.CurrentUserId == DemoUserId)
        {
            _demoState ??= new Models.ReviewStateRow { OwnerId = DemoUserId };
            _demoState.DoneAt = null;
            _demoState.StepsDone = Array.Empty<bool>();
            OnStateChanged?.Invoke();
            return;
        }
#endif
        _state ??= new Models.ReviewStateRow { OwnerId = _authService.CurrentUserId.Value };
        _state.OwnerId = _authService.CurrentUserId.Value;
        _state.DoneAt = null;
        _state.StepsDone = Array.Empty<bool>();
        _state.WeekStart = GetCurrentWeekStart();
        await UpsertAsync();
        OnStateChanged?.Invoke();
    }

    /// <summary>Persiste l'ensemble des etapes cochees (upsert serveur + cache).</summary>
    public async Task SaveStepsAsync(bool[] stepsDone)
    {
        if (_authService.CurrentUserId == null) return;
#if DEMO_MODE
        if (_authService.CurrentUserId == DemoUserId)
        {
            _demoState ??= new Models.ReviewStateRow { OwnerId = DemoUserId };
            _demoState.StepsDone = stepsDone;
            _demoState.WeekStart = GetCurrentWeekStart();
            OnStateChanged?.Invoke();
            return;
        }
#endif
        _state ??= new Models.ReviewStateRow { OwnerId = _authService.CurrentUserId.Value };
        _state.OwnerId = _authService.CurrentUserId.Value;
        _state.StepsDone = stepsDone;
        _state.WeekStart = GetCurrentWeekStart();
        // La revue est "done" quand au moins une etape est cochee ? Non : done_at est
        // pose explicitement par MarkReviewDoneAsync. On ne touche pas done_at ici.
        await UpsertAsync();
        OnStateChanged?.Invoke();
    }

#if DEMO_MODE
    internal static readonly Guid DemoUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");
#endif

    /// <summary>
    /// Called by a timer (every minute). Fires OnAutoReset when crossing Friday 16:00
    /// or when the week rolls over (local reset; le reset serveur se fait au LoadAsync).
    /// </summary>
    public void Tick()
    {
        var now = DateTime.Now;
        // Trigger: it's Friday, exactly 16:00 (within this minute), review was previously done
        if (now.DayOfWeek == DayOfWeek.Friday &&
            now.Hour == 16 && now.Minute == 0 &&
            IsReviewDoneThisWeek)
        {
#if DEMO_MODE
            if (_demoState != null) { _demoState.DoneAt = null; _demoState.StepsDone = Array.Empty<bool>(); }
#endif
            if (_state != null)
            {
                _state.DoneAt = null;
                _state.StepsDone = Array.Empty<bool>();
            }
            OnAutoReset?.Invoke();
            OnStateChanged?.Invoke();
        }
    }

    private async Task UpsertAsync()
    {
        try
        {
            await _supabase.From<Models.ReviewStateRow>().Upsert(_state!);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ReviewStateService] Upsert error (ignored): {ex.Message}");
        }
    }
}
