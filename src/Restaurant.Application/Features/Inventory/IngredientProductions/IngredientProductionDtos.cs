using System.ComponentModel.DataAnnotations;

namespace Restaurant.Application.Features.Inventory.IngredientProductions;

public sealed class IngredientProductionLineDto
{
    public Guid Id { get; set; }
    public Guid IngredientId { get; set; }
    public string IngredientName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal StockQuantitySnapshot { get; set; }
}

public class IngredientProductionDocumentListItemDto
{
    public Guid Id { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public int LineCount { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string CreatedByUserEmail { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
}

public sealed class IngredientProductionDocumentDto : IngredientProductionDocumentListItemDto
{
    public IReadOnlyList<IngredientProductionLineDto> Lines { get; set; } = [];
}

public sealed class CreateIngredientProductionLineDto
{
    [Required]
    public Guid IngredientId { get; set; }

    [Range(0.0001, double.MaxValue)]
    public decimal Quantity { get; set; }
}

public sealed class CreateIngredientProductionDocumentDto
{
    [MaxLength(100)]
    public string DocumentNumber { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Notes { get; set; }

    [MinLength(1)]
    public List<CreateIngredientProductionLineDto> Lines { get; set; } = [];
}
