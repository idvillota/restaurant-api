using Restaurant.Application.Features.Cashier;

namespace Restaurant.Application.Common.Interfaces;

public interface ICashierShiftService
{
    Task<BusinessDayContextDto> GetBusinessDayContextAsync(CancellationToken cancellationToken = default);
    Task<CashierShiftSummaryDto?> GetMyOpenShiftAsync(CancellationToken cancellationToken = default);
    Task<CashierShiftSummaryDto> OpenShiftAsync(OpenCashierShiftDto dto, CancellationToken cancellationToken = default);
    Task<CashierShiftReportDto> CloseShiftAsync(Guid shiftId, CloseCashierShiftDto dto, CancellationToken cancellationToken = default);
    Task<CashierShiftReportDto> ForceCloseShiftAsync(Guid shiftId, ForceCloseCashierShiftDto dto, CancellationToken cancellationToken = default);
    Task<CashierShiftReportDto> GetShiftReportAsync(Guid shiftId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CashierShiftSummaryDto>> ListShiftsAsync(DateOnly? businessDate, CancellationToken cancellationToken = default);
    Task<CashMovementDto> RecordCashMovementAsync(
        CreateCashMovementDto dto,
        bool canRecordCashAdjustment = false,
        CancellationToken cancellationToken = default);
    Task<CashMovementDto> VoidCashMovementAsync(
        Guid movementId,
        VoidCashMovementDto dto,
        bool canVoidClosedShift,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CashierProviderOptionDto>> ListActiveProvidersAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// Own open shift, or the single open shift when the caller may charge on it.
    /// Administrator Gral. / Administrator with no open shift may checkout with <c>ShiftId</c> null.
    /// </summary>
    Task<(Guid? ShiftId, Guid UserId)> RequireOpenShiftAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Closed-shift arqueo is frozen. Later voids become post-count adjustments and do not rewrite ExpectedCash.
    /// Kept so bill void can still call this without changing the original count.
    /// </summary>
    Task RefreshClosedShiftExpectedCashAsync(Guid shiftId, CancellationToken cancellationToken = default);
}

public interface IDailyClosureService
{
    Task<DailyClosureReportDto> GetDailyReportAsync(DateOnly businessDate, CancellationToken cancellationToken = default);
    Task<DailyClosureReportDto> CloseDailyAsync(DateOnly businessDate, CloseDailyClosureDto dto, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DailyClosureSummaryDto>> ListClosuresAsync(CancellationToken cancellationToken = default);
}
