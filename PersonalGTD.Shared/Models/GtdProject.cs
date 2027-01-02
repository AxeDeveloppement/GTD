using Newtonsoft.Json;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace PersonalGTD.Shared.Models;

[Table("projects")]
public class GtdProject : BaseModel
{
    [PrimaryKey("id", false)]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>GTD : résultat désirable (description claire de la fin du projet).</summary>
    [Column("outcome")]
    public string Outcome { get; set; } = string.Empty;

    [Column("color")]
    public string Color { get; set; } = "#4f46e5"; // Default Indigo

    [Column("owner_id")]
    public Guid? OwnerId { get; set; }

    [Column("status")]
    public GtdStatus Status { get; set; } = GtdStatus.NextAction;

    // Timestamp de dernière modification (PostgREST, migration
    // 20261231000000_sync_updated_at.sql) : curseur de la sync incrémentale.
    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    // Marqueur de suppression locale (même pattern que GtdItem.IsDeleted) :
    // jamais envoyé à PostgREST (JsonIgnore résout vers Newtonsoft), persisté
    // dans le cache IndexedDB ; la sync incrémentale ne renvoie JAMAIS une
    // ligne supprimée côté serveur, sans ce marqueur la ligne « ressuscitait »
    // au merge last-write-wins → « le projet ne se supprime pas ».
    [JsonIgnore]
    public bool IsDeleted { get; set; }
}
