using Restaurant.Domain.Common;

namespace Restaurant.Domain.Entities;

/// <summary>Batch that increases stock of production-intake ingredients (sauces).</summary>
public class IngredientProductionDocument : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    public User CreatedByUser { get; set; } = null!;
    public ICollection<IngredientProductionLine> Lines { get; set; } = new List<IngredientProductionLine>();
}
