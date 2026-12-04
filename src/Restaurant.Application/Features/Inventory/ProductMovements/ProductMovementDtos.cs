using System.ComponentModel.DataAnnotations;

namespace Restaurant.Application.Features.Inventory.ProductMovements;

public sealed class ProductMovementLineDto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal? StockQuantitySnapshot { get; set; }
    public decimal? UnitCostSnapshot { get; set; }
}

public class ProductMovementDocumentListItemDto
{
    public Guid Id { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid ProductMovementTypeId { get; set; }
    public string MovementTypeName { get; set; } = string.Empty;
    public bool IsInput { get; set; }
    public int LineCount { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string CreatedByUserEmail { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
}

public sealed class ProductMovementDocumentDto : ProductMovementDocumentListItemDto
{
    public IReadOnlyList<ProductMovementLineDto> Lines { get; set; } = [];
}

public sealed class CreateProductMovementLineDto
{
    [Required]
    public Guid ProductId { get; set; }

    [Range(0.0001, double.MaxValue)]
    public decimal Quantity { get; set; }
}

public sealed class CreateProductMovementDocumentDto
{
    [Required]
    public Guid ProductMovementTypeId { get; set; }

    /// <summary>Optional. When blank, the API assigns PMOV-yyyyMMdd-0001 (Colombia day + consecutive).</summary>
    [MaxLength(100)]
    public string DocumentNumber { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Notes { get; set; }

    [MinLength(1)]
    public List<CreateProductMovementLineDto> Lines { get; set; } = [];
}
