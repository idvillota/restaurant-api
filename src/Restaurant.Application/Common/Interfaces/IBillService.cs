using Restaurant.Application.Features.Sales.Bills;

namespace Restaurant.Application.Common.Interfaces;

public interface IBillService
{
    Task<IReadOnlyList<PayableTableGroupDto>> ListPayableByTableSearchAsync(
        string? tableSearch,
        CancellationToken cancellationToken = default);

    Task<CheckoutTotalsDto> PreviewCheckoutAsync(CheckoutPreviewDto dto, CancellationToken cancellationToken = default);

    Task<BillDto> FinalizeCheckoutAsync(FinalizeCheckoutDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Paid (and voided) bills whose PaidAtUtc falls on the Bogotá calendar days from <paramref name="startDate"/>
    /// through <paramref name="endDate"/> inclusive.
    /// </summary>
    Task<IReadOnlyList<PaidBillListItemDto>> ListPaidBillsAsync(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Logically voids a paid bill on the current operational day (inventory restore, payment refund status).
    /// Caller must enforce Administrator-only access.
    /// </summary>
    Task<PaidBillListItemDto> VoidPaidBillAsync(
        Guid billId,
        VoidPaidBillDto dto,
        CancellationToken cancellationToken = default);
}
