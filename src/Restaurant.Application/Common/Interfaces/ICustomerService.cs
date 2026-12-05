using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Crm.Customers;

namespace Restaurant.Application.Common.Interfaces;

public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default);
    Task<CustomerDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CustomerDto?> FindByTaxIdAsync(string taxId, CancellationToken cancellationToken = default);

    /// <summary>Active and inactive clients whose phone matches. Clients without a usable phone are omitted.</summary>
    Task<IReadOnlyList<CustomerDto>> FindByPhoneAsync(string phone, CancellationToken cancellationToken = default);

    /// <summary>Name contains match for delivery lookup (excludes consumidor final). Max 10.</summary>
    Task<IReadOnlyList<CustomerDto>> FindByNameAsync(string name, CancellationToken cancellationToken = default);
    Task<CustomerDto> CreateAsync(CreateCustomerDto dto, CancellationToken cancellationToken = default);
    Task<CustomerDto> UpsertDeliveryProfileAsync(StartDeliveryCustomerDto dto, CancellationToken cancellationToken = default);
    Task<CustomerDto?> UpdateAsync(Guid id, UpdateCustomerDto dto, CancellationToken cancellationToken = default);
    Task<bool> SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
