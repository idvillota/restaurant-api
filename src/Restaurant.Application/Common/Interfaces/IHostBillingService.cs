using Restaurant.Application.Features.HostBilling;

namespace Restaurant.Application.Common.Interfaces;

public interface IHostBillingService
{
    Task<HostBillingAccessDto> GetAccessAsync(CancellationToken cancellationToken = default);

    Task<HostBillingInvoiceDto?> GetCurrentInvoiceAsync(CancellationToken cancellationToken = default);

    Task SubmitForReviewAsync(CancellationToken cancellationToken = default);

    Task RunMaintenanceAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlatformHostBillingRowDto>> ListPlatformAsync(CancellationToken cancellationToken = default);

    Task SetTenantFeeAsync(Guid tenantId, decimal monthlyHostFee, CancellationToken cancellationToken = default);

    Task MarkPaidAsync(Guid invoiceId, string? note, CancellationToken cancellationToken = default);

    Task RejectReviewAsync(Guid invoiceId, string? note, CancellationToken cancellationToken = default);

    Task<HostBillingPaySettingsDto> GetPaySettingsAsync(CancellationToken cancellationToken = default);

    Task<HostBillingPaySettingsDto> UpdatePaySettingsAsync(
        UpdateHostBillingPaySettingsDto dto,
        CancellationToken cancellationToken = default);
}

public interface IHostBillingClock
{
    DateTime UtcNow { get; }

    TimeZoneInfo ResolveZone(string? timeZoneId);
}
