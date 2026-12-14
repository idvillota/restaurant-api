using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.IngredientProductions;

namespace Restaurant.Application.Common.Interfaces;

public interface IIngredientProductionDocumentService
{
    Task<PagedResult<IngredientProductionDocumentListItemDto>> ListAsync(
        ListQuery query,
        CancellationToken cancellationToken = default);

    Task<IngredientProductionDocumentDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<string> SuggestNextDocumentNumberAsync(CancellationToken cancellationToken = default);

    Task<IngredientProductionDocumentDto> CreateAsync(
        CreateIngredientProductionDocumentDto dto,
        CancellationToken cancellationToken = default);
}
