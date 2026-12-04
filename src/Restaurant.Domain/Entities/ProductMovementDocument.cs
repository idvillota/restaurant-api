using Restaurant.Domain.Common;

namespace Restaurant.Domain.Entities;

/// <summary>Append-only stock movement document for ProductUnits mode (gift, donation, consumo, baja, etc.).</summary>
public class ProductMovementDocument : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid ProductMovementTypeId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    public ProductMovementType MovementType { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
    public ICollection<ProductMovement> Lines { get; set; } = new List<ProductMovement>();
}
