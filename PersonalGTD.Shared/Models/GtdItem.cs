using Newtonsoft.Json;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace PersonalGTD.Shared.Models;

[Table("tasks")]
public class GtdItem : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("note")]
    public string Note { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    [Column("status")]
    public GtdStatus Status { get; set; } = GtdStatus.Inbox;
    
    [Column("project_id")]
    public Guid? ProjectId { get; set; }

    [Column("context_id")]
    public Guid? ContextId { get; set; }

    [Column("energy_level")]
    public int EnergyLevel { get; set; } = 3; // 1 to 5

    [Column("estimated_time")]
    [JsonConverter(typeof(IntervalToMinutesConverter))]
    public int EstimatedTimeMinutes { get; set; } = 0;

    [Column("due_date")]
    public DateTime? DueDate { get; set; }

    /// <summary>GTD : personne //de quoi la tâche est-elle en attente (délégation).</summary>
    [Column("waiting_for")]
    public string? WaitingFor { get; set; }

    /// <summary>GTD : horizon de planification (this_week, this_month, this_year, someday).</summary>
    [Column("horizon")]
    public string Horizon { get; set; } = string.Empty;

    [Column("owner_id")]
    public Guid? OwnerId { get; set; }

    // Timestamp de dernière modification (PostgREST, alimenté par le trigger SQL
    // de la migration 20261231000000_sync_updated_at.sql). Sert de curseur à la
    // sync incrémentale (phase 3) et au merge last-write-wins.
    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    // Marqueur de suppression locale (hors ligne, phase 3) : la ligne reste dans
    // le cache IndexedDB mais est exclue de l'affichage ; le DELETE réel est
    // rejoué quand le réseau revient (outbox, phase 4).
    // [JsonIgnore] résout vers Newtonsoft (using du fichier) → la propriété n'est
    // JAMAIS envoyée à Supabase (PostgREST), tout en étant bien persistée par
    // System.Text.Json (cache LocalStore), indispensable au marquage hors ligne.
    [JsonIgnore]
    public bool IsDeleted { get; set; }
}
