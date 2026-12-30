using System.ComponentModel.DataAnnotations;
using Restaurant.Domain.Enums;

namespace Restaurant.Application.Features.Catalog.Products;

public sealed class CreateProductDto
{
    public EProductType CompositionType { get; set; } = EProductType.Prepared;

    [Required]
    public Guid ProductTypeId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    [MaxLength(64)]
    public string? Barcode { get; set; }

    [Range(0, double.MaxValue)]
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Optional cost when inventory is disabled. Ignored (must be null or 0) while inventory is enabled.
    /// For combos this is the combo's own cost, not a sum of components.
    /// </summary>
    [Range(0, double.MaxValue)]
    public decimal? CostPrice { get; set; }

    /// <summary>Required when <see cref="CompositionType"/> is <see cref="EProductType.Resale"/>.</summary>
    public Guid? ResaleIngredientId { get; set; }

    [Range(0.0001, double.MaxValue)]
    public decimal ResaleQuantity { get; set; } = 1m;

    /// <summary>Required when <see cref="CompositionType"/> is <see cref="EProductType.Bundle"/>.</summary>
    public List<SetProductBundleLineDto>? BundleLines { get; set; }

    /// <summary>When true, the product is not sold on its own. Ignored for combos.</summary>
    public bool ComboOnly { get; set; }

    /// <summary>
    /// Low-stock warning. Applied only when the tenant uses product-unit stock. Null clears it.
    /// </summary>
    public decimal? MinimumStockQuantity { get; set; }

    /// <summary>When true and there is no tracking recipe, sales deduct finished-goods units.</summary>
    public bool TracksStock { get; set; }

    /// <summary>Required when <see cref="CompositionType"/> is <see cref="EProductType.ChoiceCombo"/>.</summary>
    public List<SetChoiceComboGroupDto>? ChoiceGroups { get; set; }
}

public sealed class UpdateProductDto
{
    public EProductType CompositionType { get; set; } = EProductType.Prepared;

    [Required]
    public Guid ProductTypeId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    [MaxLength(64)]
    public string? Barcode { get; set; }

    [Range(0, double.MaxValue)]
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Optional cost when inventory is disabled. Ignored (must be null or 0) while inventory is enabled.
    /// For combos this is the combo's own cost, not a sum of components.
    /// </summary>
    [Range(0, double.MaxValue)]
    public decimal? CostPrice { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Required when <see cref="CompositionType"/> is <see cref="EProductType.Resale"/>.</summary>
    public Guid? ResaleIngredientId { get; set; }

    [Range(0.0001, double.MaxValue)]
    public decimal ResaleQuantity { get; set; } = 1m;

    /// <summary>Required when <see cref="CompositionType"/> is <see cref="EProductType.Bundle"/>.</summary>
    public List<SetProductBundleLineDto>? BundleLines { get; set; }

    /// <summary>When true, the product is not sold on its own. Ignored for combos.</summary>
    public bool ComboOnly { get; set; }

    /// <summary>
    /// Low-stock warning. Applied only when the tenant uses product-unit stock. Null clears it.
    /// </summary>
    public decimal? MinimumStockQuantity { get; set; }

    /// <summary>When true and there is no tracking recipe, sales deduct finished-goods units.</summary>
    public bool TracksStock { get; set; }

    /// <summary>Required when <see cref="CompositionType"/> is <see cref="EProductType.ChoiceCombo"/>.</summary>
    public List<SetChoiceComboGroupDto>? ChoiceGroups { get; set; }
}
