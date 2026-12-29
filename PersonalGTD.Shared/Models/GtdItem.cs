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
}
