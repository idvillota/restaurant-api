using Restaurant.Application.Features.Sales.Bills;

namespace Restaurant.Application.Common.Interfaces;

public interface ITenantSettingsService
{
    Task<TenantSettingsDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Read operating flags without syncing DIAN consecutive numbers.
    /// </summary>
    Task<TenantSettingsDto> GetOperatingAsync(CancellationToken cancellationToken = default);

    Task<TenantSettingsDto> UpdateAsync(UpdateTenantSettingsDto dto, CancellationToken cancellationToken = default);

    Task<TenantSettingsDto> SetLogoAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default);

    Task<TenantSettingsDto> RemoveLogoAsync(CancellationToken cancellationToken = default);
}
