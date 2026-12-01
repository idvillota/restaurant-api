using Restaurant.Domain.Common;

namespace Restaurant.Domain.Entities;

/// <summary>Typed entrada/salida for product-unit stock (not used in ingredients mode).</summary>
public class ProductMovementType : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsInput { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ProductMovementDocument> Documents { get; set; } = new List<ProductMovementDocument>();
}
