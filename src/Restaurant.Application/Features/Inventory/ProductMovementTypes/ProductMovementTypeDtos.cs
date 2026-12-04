using System.ComponentModel.DataAnnotations;

namespace Restaurant.Application.Features.Inventory.ProductMovementTypes;

public sealed class ProductMovementTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsInput { get; set; }
    public bool IsActive { get; set; }
}

public sealed class CreateProductMovementTypeDto
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    public bool IsInput { get; set; }
}

public sealed class UpdateProductMovementTypeDto
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    public bool IsInput { get; set; }
    public bool IsActive { get; set; } = true;
}
