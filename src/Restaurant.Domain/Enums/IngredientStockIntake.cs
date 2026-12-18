namespace Restaurant.Domain.Enums;

/// <summary>How this ingredient’s stock is increased.</summary>
public enum IngredientStockIntake
{
    /// <summary>Purchases (beverages, bought goods).</summary>
    Purchase = 0,

    /// <summary>In-house production (sauces, prep).</summary>
    Production = 1,
}
