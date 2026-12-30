using Restaurant.Domain.Enums;

namespace Restaurant.Application.Features.Catalog;

public sealed class ProductListItemDto
{
    public Guid Id { get; set; }
    public EProductType CompositionType { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Barcode { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public Guid ProductTypeId { get; set; }
    public string ProductTypeName { get; set; } = string.Empty;
    public string? ImagePath { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; }

    /// <summary>Hidden from the menu. Can be chosen inside a combo.</summary>
    public bool ComboOnly { get; set; }
    public int? LunchTicketPackSize { get; set; }
    public bool IsLunchTicketRedeemable { get; set; }
    /// <summary>Finished-goods units when this product deducts unit stock.</summary>
    public decimal StockQuantity { get; set; }

    /// <summary>When true and there is no tracking recipe, sales deduct unit stock.</summary>
    public bool TracksStock { get; set; }

    /// <summary>Low-stock warning level. Null means no warning. Only used in product-unit stock mode.</summary>
    public decimal? MinimumStockQuantity { get; set; }
}

public sealed class ProductMenuDto
{
    public IReadOnlyList<ProductListItemDto> Products { get; set; } = [];
}
