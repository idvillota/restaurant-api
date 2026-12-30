using System.ComponentModel.DataAnnotations;
using Restaurant.Domain.Enums;

namespace Restaurant.Application.Features.Cashier;

public sealed class OpenCashierShiftDto
{
    [Range(0, double.MaxValue)]
    public decimal OpeningFloat { get; set; }

    [MaxLength(120)]
    public string? CashierDisplayName { get; set; }
}

public sealed class CloseCashierShiftDto
{
    [Range(0, double.MaxValue)]
    public decimal CountedCash { get; set; }

    [MaxLength(500)]
    public string? ClosingNotes { get; set; }
}

public sealed class ForceCloseCashierShiftDto
{
    [Range(0, double.MaxValue)]
    public decimal CountedCash { get; set; }

    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    public bool ConfirmCashierUnavailable { get; set; }
}

public sealed class CashierShiftSummaryDto
{
    public Guid Id { get; set; }
    public Guid CashierUserId { get; set; }
    public string CashierEmail { get; set; } = string.Empty;
    public CashierShiftStatus Status { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DateTime OpenedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public decimal OpeningFloat { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? CountedCash { get; set; }
    public decimal? CashOverShort { get; set; }
    /// <summary>Live expected cash after later voids. Null while the shift is open.</summary>
    public decimal? LiveExpectedCash { get; set; }
    /// <summary>Live expected cash minus the frozen arqueo. Null while the shift is open.</summary>
    public decimal? PostCountAdjustment { get; set; }
    public bool HasClosurePdf { get; set; }
    public bool IsForceClosed { get; set; }
    public string? ClosedByEmail { get; set; }
    public string? ClosingNotes { get; set; }
}

public sealed class ShiftPaymentLineDto
{
    public Guid PaymentId { get; set; }
    public Guid BillId { get; set; }
    public string BillNumber { get; set; } = string.Empty;
    public string? TableCodes { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public string? ExternalReference { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public Guid? CashierShiftId { get; set; }
}

public sealed class ShiftTotalsByMethodDto
{
    public PaymentMethod Method { get; set; }
    public decimal Total { get; set; }
    public int Count { get; set; }
}

public sealed class CashMovementDto
{
    public Guid Id { get; set; }
    public CashMovementType MovementType { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod? Method { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid? PurchaseId { get; set; }
    public Guid? ProviderId { get; set; }
    public string? ProviderName { get; set; }
    /// <summary>False = listed on reports only; omitted/true counts toward cash totals.</summary>
    public bool IsCashDrawerPayment { get; set; } = true;
    public DateTime OccurredAtUtc { get; set; }
    public bool IsVoided { get; set; }
    public DateTime? VoidedAtUtc { get; set; }
    public string? VoidReason { get; set; }
}

public sealed class VoidCashMovementDto
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}

public sealed class CashierShiftReportDto
{
    public CashierShiftSummaryDto Shift { get; set; } = null!;
    public decimal TotalSales { get; set; }
    public decimal VitrinaCafeSales { get; set; }
    public bool SeparateVitrinaCafeSales { get; set; }
    public int BillCount { get; set; }
    public IReadOnlyList<ShiftTotalsByMethodDto> TotalsByMethod { get; set; } = [];
    public IReadOnlyList<ShiftPaymentLineDto> Payments { get; set; } = [];
    public IReadOnlyList<CashMovementDto> CashOutflows { get; set; } = [];
    public decimal CashOutflowTotal { get; set; }
    public IReadOnlyList<CashMovementDto> CashInflows { get; set; } = [];
    public decimal CashInflowTotal { get; set; }
}

public sealed class CreateCashMovementDto
{
  public CashMovementType MovementType { get; set; }

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    public PaymentMethod? Method { get; set; }

    [Required, MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    public Guid? PurchaseId { get; set; }

    public Guid? ProviderId { get; set; }

    public Guid? CashierShiftId { get; set; }

    /// <summary>Omitted defaults to true so older clients keep counting the outflow.</summary>
    public bool IsCashDrawerPayment { get; set; } = true;
}

public sealed class CashierProviderOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class DailyClosureSummaryDto
{
    public DateOnly BusinessDate { get; set; }
    public DailyClosureStatus Status { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public string? ClosedByEmail { get; set; }
}

public sealed class DailyShiftRollupDto
{
    public Guid ShiftId { get; set; }
    public Guid CashierUserId { get; set; }
    public string CashierEmail { get; set; } = string.Empty;
    public DateTime OpenedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public CashierShiftStatus Status { get; set; }
    public decimal OpeningFloat { get; set; }
    public decimal TotalSales { get; set; }
    public decimal VitrinaCafeSales { get; set; }
    public decimal CashSales { get; set; }
    public decimal CardSales { get; set; }
    public decimal TransferSales { get; set; }
    public decimal RappiSales { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? CountedCash { get; set; }
    public decimal? CashOverShort { get; set; }
    public decimal? PostCountAdjustment { get; set; }
    public bool IsForceClosed { get; set; }
}

public sealed class DailyClosureBusyTableDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public bool IsDeliverySlot { get; set; }
}

public sealed class DailyClosureOpenOrderDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public bool IsDelivery { get; set; }
    public bool IsCounterPickup { get; set; }
    public bool IsSalon { get; set; }
    public bool IsDraft { get; set; }
}

public sealed class DailyClosureReportDto
{
    /// <summary>Set when the day was just closed; use to open shifts for late sales on the next operational day.</summary>
    public DateOnly? NextOperationalBusinessDate { get; set; }

    public DailyClosureSummaryDto Closure { get; set; } = null!;
    public bool CanClose { get; set; }
    public IReadOnlyList<string> CloseBlockers { get; set; } = [];
    public IReadOnlyList<DailyClosureBusyTableDto> BusyTables { get; set; } = [];
    public IReadOnlyList<DailyClosureOpenOrderDto> OpenOrders { get; set; } = [];
    public DateOnly CurrentOperationalBusinessDate { get; set; }
    public bool RequirePriorDayCloseBeforeNewShift { get; set; }
    public DateOnly? PendingPriorBusinessDate { get; set; }
    public decimal TotalSales { get; set; }
    public decimal VitrinaCafeSales { get; set; }
    public bool SeparateVitrinaCafeSales { get; set; }
    public int BillCount { get; set; }
    public decimal TotalCashIn { get; set; }
    public decimal TotalCard { get; set; }
    public decimal TotalTransfer { get; set; }
    public decimal TotalRappi { get; set; }
    public decimal TotalOther { get; set; }
    public decimal TotalCashOutflows { get; set; }
    public decimal TotalCashInflows { get; set; }
    public decimal NetCash { get; set; }
    public decimal TotalOpeningFloat { get; set; }
    public decimal TotalExpectedCash { get; set; }
    public decimal TotalCountedCash { get; set; }
    public decimal TotalCashOverShort { get; set; }
    public decimal TotalPostCountAdjustment { get; set; }
    public bool RequiresOverShortAcknowledgement { get; set; }
    public IReadOnlyList<DailyShiftRollupDto> Shifts { get; set; } = [];
    public IReadOnlyList<CashMovementDto> CashOutflows { get; set; } = [];
    public IReadOnlyList<CashMovementDto> CashInflows { get; set; } = [];
    public IReadOnlyList<ShiftPaymentLineDto> Payments { get; set; } = [];
}

public sealed class CloseDailyClosureDto
{
    [MaxLength(500)]
    public string? Notes { get; set; }

    public bool AcknowledgeOverShort { get; set; }
}

public sealed class PendingPriorOpenShiftDto
{
    public Guid Id { get; set; }
    public Guid CashierUserId { get; set; }
    public string CashierEmail { get; set; } = string.Empty;
    public DateTime OpenedAtUtc { get; set; }
    public decimal OpeningFloat { get; set; }
}

public sealed class BusinessDayContextDto
{
    public DateOnly BusinessDate { get; set; }
    /// <summary>Operational date from clock and cutoff only (before manual advance).</summary>
    public DateOnly ClockBusinessDate { get; set; }
    public bool IsAdvancedBeyondClock { get; set; }
    public int OperationalDayCutoffHour { get; set; }
    public DailyClosureStatus DailyClosureStatus { get; set; }
    public int OpenShiftsCount { get; set; }
    public Guid CurrentUserId { get; set; }
    public CashierShiftSummaryDto? MyOpenShift { get; set; }

    /// <summary>Last counted cash for this cashier, or the last counted cash in the tenant.</summary>
    public decimal? SuggestedOpeningFloat { get; set; }

    /// <summary>
    /// When true, opening a shift should collect a typed cashier display name.
    /// Exposed here so cashiers (without settings.tenant) still see the field.
    /// </summary>
    public bool CashierNameOnShiftEnabled { get; set; }

    /// <summary>When true, opening a shift on a new day is blocked until prior activity dates are closed.</summary>
    public bool RequirePriorDayCloseBeforeNewShift { get; set; }

    /// <summary>Oldest prior operational date with activity that is still Open. Null if none or the setting is off.</summary>
    public DateOnly? PendingPriorBusinessDate { get; set; }

    public IReadOnlyList<PendingPriorOpenShiftDto> PendingPriorOpenShifts { get; set; } = [];

    /// <summary>Open shift from a previous operational date that this cashier must close with a real arqueo.</summary>
    public CashierShiftSummaryDto? MyPendingCloseShift { get; set; }
}
