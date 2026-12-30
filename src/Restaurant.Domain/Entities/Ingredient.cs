using Restaurant.Domain.Common;
using Restaurant.Domain.Enums;

namespace Restaurant.Domain.Entities;

public class Ingredient : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid IngredientCategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public IngredientUnit Unit { get; set; }
    public decimal? UnitCost { get; set; }
    public decimal? StockQuantity { get; set; }
    public decimal? ReorderLevel { get; set; }

    /// <summary>Purchase (default) or in-house production. Sales still deduct via recipes.</summary>
    public IngredientStockIntake StockIntake { get; set; } = IngredientStockIntake.Purchase;

    /// <summary>When false, sales do not deduct or require this ingredient even if it is on a recipe.</summary>
    public bool TracksStock { get; set; } = true;

    public bool IsActive { get; set; } = true;

    public IngredientCategory IngredientCategory { get; set; } = null!;
    public ICollection<ProductIngredient> ProductIngredients { get; set; } = new List<ProductIngredient>();
}
