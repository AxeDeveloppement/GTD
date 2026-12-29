using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace PersonalGTD.Shared.Models;

/// <summary>
/// GTD : état persisté côté serveur de la revue hebdomadaire (une ligne par utilisateur).
/// Remplace la persistance localStorage d'origine (audit MAJ-03).
/// Table : supabase/migrations/20261229030000_review_state.sql
/// </summary>
[Table("review_state")]
public class ReviewStateRow : BaseModel
{
    [PrimaryKey("owner_id", false)]
    public Guid OwnerId { get; set; }

    /// <summary>UTC du moment où la revue a été marquée faite (null = jamais / reset).</summary>
    [Column("done_at")]
    public DateTime? DoneAt { get; set; }

    /// <summary>Tableau booléen : chaque étape cochée (ordre de WeeklyReview.razor).</summary>
    [Column("steps_done")]
    public bool[] StepsDone { get; set; } = Array.Empty<bool>();

    /// <summary>Lundi de la semaine ISO de la revue (reset automatique).</summary>
    [Column("week_start")]
    public DateTime WeekStart { get; set; } = DateTime.UtcNow;
}