using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.ProductMovementTypes;

namespace Restaurant.Application.Common.Interfaces;

public interface IProductMovementTypeService
{
    Task<PagedResult<ProductMovementTypeDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default);
    Task<ProductMovementTypeDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProductMovementTypeDto> CreateAsync(CreateProductMovementTypeDto dto, CancellationToken cancellationToken = default);
    Task<ProductMovementTypeDto?> UpdateAsync(Guid id, UpdateProductMovementTypeDto dto, CancellationToken cancellationToken = default);
    Task<bool> SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
