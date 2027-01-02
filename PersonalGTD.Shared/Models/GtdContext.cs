using Newtonsoft.Json;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace PersonalGTD.Shared.Models;

[Table("contexts")]
public class GtdContext : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("color")]
    public string Color { get; set; } = "#94a3b8"; // Default Slate

    [Column("owner_id")]
    public Guid? OwnerId { get; set; }

    // Timestamp de dernière modification (PostgREST, migration
    // 20261231000000_sync_updated_at.sql) : curseur de la sync incrémentale.
    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    // Marqueur de suppression locale (même pattern que GtdItem.IsDeleted) :
    // jamais envoyé à PostgREST, persisté dans le cache IndexedDB — sans lui,
    // un contexte supprimé « ressuscitait » au merge last-write-wins.
    [JsonIgnore]
    public bool IsDeleted { get; set; }
}
