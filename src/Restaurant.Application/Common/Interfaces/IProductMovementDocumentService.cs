using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.ProductMovements;

namespace Restaurant.Application.Common.Interfaces;

public interface IProductMovementDocumentService
{
    Task<PagedResult<ProductMovementDocumentListItemDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default);
    Task<ProductMovementDocumentDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProductMovementDocumentDto> CreateAsync(CreateProductMovementDocumentDto dto, CancellationToken cancellationToken = default);
}
