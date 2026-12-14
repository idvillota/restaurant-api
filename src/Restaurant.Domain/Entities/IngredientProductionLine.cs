using Restaurant.Domain.Common;

namespace Restaurant.Domain.Entities;

public class IngredientProductionLine : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid IngredientProductionDocumentId { get; set; }
    public Guid IngredientId { get; set; }
    public decimal Quantity { get; set; }
    public decimal StockQuantitySnapshot { get; set; }

    public IngredientProductionDocument Document { get; set; } = null!;
    public Ingredient Ingredient { get; set; } = null!;
}
