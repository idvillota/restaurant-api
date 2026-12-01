using Restaurant.Domain.Common;

namespace Restaurant.Domain.Entities;

public class ProductMovement : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid ProductMovementDocumentId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal? StockQuantitySnapshot { get; set; }
    public decimal? UnitCostSnapshot { get; set; }

    public ProductMovementDocument Document { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
