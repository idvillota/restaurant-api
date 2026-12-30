using System.ComponentModel.DataAnnotations;
using Restaurant.Domain.Enums;

namespace Restaurant.Application.Features.Catalog.Ingredients;

public sealed class IngredientDto
{
    public Guid Id { get; set; }
    public Guid IngredientCategoryId { get; set; }
    public string IngredientCategoryName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public IngredientUnit Unit { get; set; }
    public decimal? UnitCost { get; set; }
    public decimal? StockQuantity { get; set; }
    public decimal? ReorderLevel { get; set; }
    public IngredientStockIntake StockIntake { get; set; }
    public bool TracksStock { get; set; }
    public bool IsActive { get; set; }
}

public sealed class CreateIngredientDto
{
    [Required]
    public Guid IngredientCategoryId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public IngredientUnit? Unit { get; set; }

    [Range(0, double.MaxValue)]
    public decimal? ReorderLevel { get; set; }

    [Range(0, double.MaxValue)]
    public decimal? UnitCost { get; set; }

    public IngredientStockIntake StockIntake { get; set; } = IngredientStockIntake.Purchase;

    public bool TracksStock { get; set; } = true;
}

public sealed class UpdateIngredientDto
{
    [Required]
    public Guid IngredientCategoryId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public IngredientUnit? Unit { get; set; }

    [Range(0, double.MaxValue)]
    public decimal? ReorderLevel { get; set; }

    public IngredientStockIntake StockIntake { get; set; } = IngredientStockIntake.Purchase;

    public bool TracksStock { get; set; } = true;

    public bool IsActive { get; set; } = true;
}
