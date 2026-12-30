using Restaurant.Domain.Common;
using Restaurant.Domain.Enums;

namespace Restaurant.Domain.Entities;

public class Product : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid ProductTypeId { get; set; }
    public EProductType CompositionType { get; set; } = EProductType.Prepared;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Optional product barcode / sticker code (unique per tenant when set).
    /// Used for sales and production scan entry.
    /// </summary>
    public string? Barcode { get; set; }

    public string? ImagePath { get; set; }
    public decimal UnitPrice { get; set; }
    /// <summary>Used as product cost when tenant inventory is off. Ignored for COGS while inventory is on.</summary>
    public decimal ManualCostPrice { get; set; }

    /// <summary>
    /// Finished-goods units. Increased by production documents; decreased on sale when this
    /// product uses unit stock (no tracking recipe, or <see cref="TracksStock"/>).
    /// </summary>
    public decimal StockQuantity { get; set; }

    /// <summary>
    /// When true and the product has no tracking recipe, sales deduct <see cref="StockQuantity"/>.
    /// Recipes still deduct ingredients that themselves track stock.
    /// </summary>
    public bool TracksStock { get; set; }

    /// <summary>
    /// Warn when <see cref="StockQuantity"/> is at or below this value.
    /// Used only while stock control is product units. Null means no warning. Does not block a sale.
    /// </summary>
    public decimal? MinimumStockQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// When true, the product is hidden from the menu and cannot be sold on its own.
    /// It can still be chosen inside a combo.
    /// </summary>
    public bool ComboOnly { get; set; }

    /// <summary>
    /// When set (e.g. 10 or 20), selling this product creates a prepaid lunch-ticket booklet.
    /// Null means the product is not a tiquetera pack.
    /// </summary>
    public int? LunchTicketPackSize { get; set; }

    /// <summary>
    /// When true, this product may be paid only with payment method Tiquetera (typically Almuerzo).
    /// </summary>
    public bool IsLunchTicketRedeemable { get; set; }

    public ProductType ProductType { get; set; } = null!;
    public ICollection<ProductIngredient> ProductIngredients { get; set; } = new List<ProductIngredient>();
    public ICollection<ProductBundleLine> BundleComponents { get; set; } = new List<ProductBundleLine>();
    public ICollection<SalesOrderLine> SalesOrderLines { get; set; } = new List<SalesOrderLine>();
}
