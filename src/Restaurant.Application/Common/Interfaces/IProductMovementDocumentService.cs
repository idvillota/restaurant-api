using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.ProductMovements;

namespace Restaurant.Application.Common.Interfaces;

public interface IProductMovementDocumentService
{
    Task<PagedResult<ProductMovementDocumentListItemDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default);
    Task<ProductMovementDocumentDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProductMovementDocumentDto> CreateAsync(CreateProductMovementDocumentDto dto, CancellationToken cancellationToken = default);

    /// <summary>Next suggested number for the create dialog (PMOV-yyyyMMdd-####).</summary>
    Task<string> SuggestNextDocumentNumberAsync(CancellationToken cancellationToken = default);
}
