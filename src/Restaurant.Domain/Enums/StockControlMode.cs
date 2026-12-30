namespace Restaurant.Domain.Enums;

/// <summary>
/// How the tenant tracks sellable availability.
/// Inventory (Ingredients or legacy ProductUnits) uses recipes and/or product units per item.
/// </summary>
public enum StockControlMode
{
    /// <summary>Inventory on: recipes, production, and resale units. Per-item flags decide what deducts.</summary>
    Ingredients = 0,

    /// <summary>No stock checks or deductions.</summary>
    None = 1,

    /// <summary>Legacy product-unit-only tenants. Treated as inventory; empty recipes still deduct units.</summary>
    ProductUnits = 2,
}
