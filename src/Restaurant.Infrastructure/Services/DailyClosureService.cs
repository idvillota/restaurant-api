using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common;
using Restaurant.Application.Features.Cashier;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Domain.Sales;
using Restaurant.Infrastructure.Common;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Services;

public sealed class DailyClosureService : IDailyClosureService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IPlanillaPdfService _planillaPdf;
    private readonly IOperationalBusinessDayService _operationalDay;

    public DailyClosureService(
        ApplicationDbContext db,
        ICurrentTenantContext tenantContext,
        IPlanillaPdfService planillaPdf,
        IOperationalBusinessDayService operationalDay)
    {
        _db = db;
        _tenantContext = tenantContext;
        _planillaPdf = planillaPdf;
        _operationalDay = operationalDay;
    }

    public async Task<DailyClosureReportDto> GetDailyReportAsync(
        DateOnly businessDate,
        CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var showShiftName = await _db.TenantSettings.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .Select(s => (bool?)s.CashierNameOnShiftEnabled)
            .FirstOrDefaultAsync(cancellationToken) == true;
        return await BuildDailyReportAsync(tenantId, businessDate, cancellationToken);
    }

    public async Task<DailyClosureReportDto> CloseDailyAsync(
        DateOnly businessDate,
        CloseDailyClosureDto dto,
        CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var userId = ResolveUserId();
        var currentDay = await _operationalDay.ResolveAsync(cancellationToken);
        var nextBusinessDate = businessDate.AddDays(1);

        if (_db.Database.IsRelational())
        {
            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await CloseDailyCoreAsync(
                    tenantId, userId, businessDate, currentDay.BusinessDate, nextBusinessDate, dto, cancellationToken);
            });
        }
        else
        {
            await CloseDailyCoreAsync(
                tenantId, userId, businessDate, currentDay.BusinessDate, nextBusinessDate, dto, cancellationToken);
        }

        try
        {
            await _planillaPdf.GenerateDailyPlanillaAsync(businessDate, cancellationToken);
        }
        catch
        {
            // Day is already closed; PDF can be generated on download.
        }

        var report = await BuildDailyReportAsync(tenantId, businessDate, cancellationToken);
        report.NextOperationalBusinessDate = businessDate >= currentDay.BusinessDate
            ? nextBusinessDate
            : currentDay.BusinessDate;
        return report;
    }

    private async Task CloseDailyCoreAsync(
        Guid tenantId,
        Guid userId,
        DateOnly businessDate,
        DateOnly currentOperationalDate,
        DateOnly nextBusinessDate,
        CloseDailyClosureDto dto,
        CancellationToken cancellationToken)
    {
        _db.ChangeTracker.Clear();

        IDbContextTransaction? transaction = null;
        if (_db.Database.IsRelational())
        {
            transaction = await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"TenantSettings\" WHERE \"TenantId\" = {tenantId} FOR UPDATE",
                cancellationToken);
        }

        try
        {
            var existing = await _db.DailyClosures
                .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.BusinessDate == businessDate, cancellationToken);
            if (existing?.Status == DailyClosureStatus.Closed)
            {
                if (transaction is not null)
                    await transaction.CommitAsync(cancellationToken);
                return;
            }

            var readiness = await DailyCloseReadiness.EvaluateAsync(
                _db, tenantId, businessDate, currentOperationalDate, cancellationToken);
            if (!readiness.CanClose)
                throw new InvalidOperationException(DailyCloseReadiness.FirstBlockerOrDefault(readiness));

            var preview = await BuildDailyReportAsync(tenantId, businessDate, cancellationToken);
            if (preview.RequiresOverShortAcknowledgement && !dto.AcknowledgeOverShort)
                throw new InvalidOperationException(
                    "Confirme la diferencia de caja del día antes de cerrar.");

            var closure = existing;
            if (closure is null)
            {
                closure = new DailyClosure
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    BusinessDate = businessDate,
                    Status = DailyClosureStatus.Open,
                };
                await _db.DailyClosures.AddAsync(closure, cancellationToken);
            }

            closure.Status = DailyClosureStatus.Closed;
            closure.ClosedAtUtc = DateTime.UtcNow;
            closure.ClosedByUserId = userId;
            closure.Notes = dto.Notes?.Trim();
            closure.PlanillaOverShort = preview.TotalCashOverShort;

            var settings = await GetOrCreateTenantSettingsAsync(tenantId, cancellationToken);
            if (businessDate >= currentOperationalDate)
                settings.ActiveOperationalBusinessDate = nextBusinessDate;
            await _db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (transaction is not null)
                await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            if (transaction is not null)
                await transaction.DisposeAsync();
        }
    }

    private async Task<TenantSettings> GetOrCreateTenantSettingsAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var settings = await _db.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, cancellationToken);
        if (settings is not null)
            return settings;

        settings = new TenantSettings
        {
            TenantId = tenantId,
            MaxDiscountPercent = 10m,
            OperationalDayCutoffHour = 4,
        };
        await _db.TenantSettings.AddAsync(settings, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return settings;
    }

    public async Task<IReadOnlyList<DailyClosureSummaryDto>> ListClosuresAsync(
        CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        return await _db.DailyClosures
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .OrderByDescending(c => c.BusinessDate)
            .Take(90)
            .Select(c => new DailyClosureSummaryDto
            {
                BusinessDate = c.BusinessDate,
                Status = c.Status,
                ClosedAtUtc = c.ClosedAtUtc,
                ClosedByEmail = c.ClosedByUser != null ? c.ClosedByUser.Email : null,
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<DailyClosureReportDto> BuildDailyReportAsync(
        Guid tenantId,
        DateOnly businessDate,
        CancellationToken cancellationToken)
    {
        var showShiftName = await _db.TenantSettings.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .Select(s => (bool?)s.CashierNameOnShiftEnabled)
            .FirstOrDefaultAsync(cancellationToken) == true;

        var closureSummary = await _db.DailyClosures
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.BusinessDate == businessDate)
            .Select(c => new DailyClosureSummaryDto
            {
                BusinessDate = businessDate,
                Status = c.Status,
                ClosedAtUtc = c.ClosedAtUtc,
                ClosedByEmail = c.ClosedByUser != null ? c.ClosedByUser.Email : null,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? new DailyClosureSummaryDto
            {
                BusinessDate = businessDate,
                Status = DailyClosureStatus.Open,
            };

        var shifts = await _db.CashierShifts
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.BusinessDate == businessDate)
            .OrderBy(s => s.OpenedAtUtc)
            .Select(s => new
            {
                s.Id,
                s.CashierUserId,
                s.OpenedAtUtc,
                s.ClosedAtUtc,
                s.Status,
                s.OpeningFloat,
                s.CountedCash,
                s.ExpectedCash,
                s.CashierDisplayName,
                s.IsForceClosed,
                CashierEmail = s.CashierUser.Email,
            })
            .ToListAsync(cancellationToken);

        var shiftIds = shifts.Select(s => s.Id).ToList();

        var paymentRows = shiftIds.Count == 0
            ? []
            : await _db.Payments
                .AsNoTracking()
                .Where(p =>
                    p.CashierShiftId != null
                    && shiftIds.Contains(p.CashierShiftId.Value)
                    && p.Status == PaymentStatus.Completed)
                .Join(
                    _db.Bills.AsNoTracking(),
                    p => p.BillId,
                    b => b.Id,
                    (p, b) => new
                    {
                        p.Id,
                        ShiftId = p.CashierShiftId!.Value,
                        BillId = b.Id,
                        BillNumber = b.Number,
                        TableCodes = b.TableCodesSnapshot,
                        p.Amount,
                        p.Method,
                        p.ExternalReference,
                        p.PaidAtUtc,
                    })
                .OrderBy(p => p.PaidAtUtc)
                .ToListAsync(cancellationToken);

        var payments = paymentRows
            .Select(p => new ShiftPaymentLineDto
            {
                PaymentId = p.Id,
                BillId = p.BillId,
                BillNumber = p.BillNumber,
                TableCodes = p.TableCodes,
                Amount = p.Amount,
                Method = p.Method,
                ExternalReference = p.ExternalReference,
                PaidAtUtc = p.PaidAtUtc,
                CashierShiftId = p.ShiftId,
            })
            .ToList();

        var shiftlessRows = await ShiftlessCheckoutPayments.ForBusinessDateAsync(
            _db, tenantId, businessDate, cancellationToken);
        payments.AddRange(shiftlessRows.Select(ShiftlessCheckoutPayments.ToLine));

        await ShiftPaymentTableCodes.FillMissingAsync(_db, payments, cancellationToken);

        var movements = await _db.CashMovements
            .AsNoTracking()
            .Include(m => m.Provider)
            .Where(m =>
                m.TenantId == tenantId
                && m.BusinessDate == businessDate
                && (CashMovementKinds.OutflowTypes.Contains(m.MovementType)
                    || m.MovementType == CashMovementType.AdjustmentIn))
            .OrderBy(m => m.OccurredAtUtc)
            .ToListAsync(cancellationToken);
        var outflows = movements.Where(m => CashMovementKinds.IsOutflow(m.MovementType)).ToList();
        var inflows = movements.Where(m => CashMovementKinds.IsInflow(m.MovementType)).ToList();

        var paymentsByShift = paymentRows.ToLookup(p => p.ShiftId);
        var separateVitrina = await VitrinaCafeBillTotals.IsSeparateEnabledAsync(_db, cancellationToken);
        var vitrinaByBill = separateVitrina
            ? await VitrinaCafeBillTotals.SumByBillAsync(
                _db,
                payments.Select(p => p.BillId).Distinct().ToList(),
                cancellationToken)
            : [];

        var shiftRollups = shifts.Select(shift =>
        {
            var shiftPayments = paymentsByShift[shift.Id].ToList();
            var collected = shiftPayments.Sum(p => p.Amount);
            decimal generalSales;
            decimal vitrinaSales;
            if (separateVitrina)
            {
                var vitrina = shiftPayments
                    .Select(p => p.BillId)
                    .Distinct()
                    .Sum(billId => vitrinaByBill.GetValueOrDefault(billId));
                (generalSales, vitrinaSales) = VitrinaCafeProductType.SplitCollected(collected, vitrina);
            }
            else
            {
                generalSales = collected;
                vitrinaSales = 0m;
            }
            var cashSales = shiftPayments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
            var shiftOutflows = outflows
                .Where(m =>
                    m.CashierShiftId == shift.Id
                    && m.IsCashDrawerPayment
                    && m.VoidedAtUtc is null)
                .Sum(m => m.Amount);
            var shiftInflows = inflows
                .Where(m =>
                    m.CashierShiftId == shift.Id
                    && m.IsCashDrawerPayment
                    && m.VoidedAtUtc is null)
                .Sum(m => m.Amount);
            decimal? postCount = null;
            if (shift.Status == CashierShiftStatus.Closed && shift.ExpectedCash is not null)
            {
                var liveExpected = decimal.Round(
                    shift.OpeningFloat + cashSales - shiftOutflows + shiftInflows,
                    2,
                    MidpointRounding.AwayFromZero);
                postCount = liveExpected - shift.ExpectedCash;
            }

            return new DailyShiftRollupDto
            {
                ShiftId = shift.Id,
                CashierUserId = shift.CashierUserId,
                CashierEmail = showShiftName
                    ? string.IsNullOrWhiteSpace(shift.CashierDisplayName)
                        ? shift.CashierEmail
                        : shift.CashierDisplayName.Trim()
                    : shift.CashierEmail,
                OpenedAtUtc = shift.OpenedAtUtc,
                ClosedAtUtc = shift.ClosedAtUtc,
                Status = shift.Status,
                OpeningFloat = shift.OpeningFloat,
                TotalSales = generalSales,
                VitrinaCafeSales = vitrinaSales,
                CashSales = cashSales,
                CardSales = shiftPayments.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount),
                TransferSales = shiftPayments.Where(p => p.Method == PaymentMethod.Transfer).Sum(p => p.Amount),
                RappiSales = shiftPayments.Where(p => p.Method == PaymentMethod.Rappi).Sum(p => p.Amount),
                ExpectedCash = shift.ExpectedCash,
                CountedCash = shift.CountedCash,
                CashOverShort = shift.CountedCash - shift.ExpectedCash,
                PostCountAdjustment = postCount,
                IsForceClosed = shift.IsForceClosed,
            };
        }).ToList();

        var totalCash = payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        var totalCard = payments.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount);
        var totalTransfer = payments.Where(p => p.Method == PaymentMethod.Transfer).Sum(p => p.Amount);
        var totalRappi = payments.Where(p => p.Method == PaymentMethod.Rappi).Sum(p => p.Amount);
        var totalOther = payments.Where(p => p.Method == PaymentMethod.Other).Sum(p => p.Amount);
        var totalOutflows = outflows
            .Where(m => m.IsCashDrawerPayment && m.VoidedAtUtc is null)
            .Sum(m => m.Amount);
        var totalInflows = inflows
            .Where(m => m.IsCashDrawerPayment && m.VoidedAtUtc is null)
            .Sum(m => m.Amount);
        var collected = payments.Sum(p => p.Amount);
        decimal totalSales;
        decimal vitrinaCafeSales;
        if (separateVitrina)
            (totalSales, vitrinaCafeSales) = VitrinaCafeProductType.SplitCollected(
                collected,
                vitrinaByBill.Values.Sum());
        else
        {
            totalSales = collected;
            vitrinaCafeSales = 0m;
        }

        var currentDay = await _operationalDay.ResolveAsync(cancellationToken);
        var readiness = await DailyCloseReadiness.EvaluateAsync(
            _db, tenantId, businessDate, currentDay.BusinessDate, cancellationToken);

        var closedRollups = shiftRollups.Where(s => s.Status == CashierShiftStatus.Closed).ToList();
        var totalOpeningFloat = closedRollups.Sum(s => s.OpeningFloat);
        var totalExpectedCash = closedRollups.Sum(s => s.ExpectedCash ?? 0m);
        var totalCountedCash = closedRollups.Sum(s => s.CountedCash ?? 0m);
        var totalCashOverShort = closedRollups.Sum(s => s.CashOverShort ?? 0m);
        var totalPostCountAdjustment = closedRollups.Sum(s => s.PostCountAdjustment ?? 0m);

        return new DailyClosureReportDto
        {
            Closure = closureSummary,
            CanClose = readiness.CanClose,
            CloseBlockers = readiness.Blockers,
            BusyTables = readiness.BusyTables,
            OpenOrders = readiness.OpenOrders,
            CurrentOperationalBusinessDate = currentDay.BusinessDate,
            RequirePriorDayCloseBeforeNewShift = readiness.RequirePriorDayCloseBeforeNewShift,
            PendingPriorBusinessDate = readiness.PendingPriorBusinessDate,
            TotalSales = totalSales,
            VitrinaCafeSales = vitrinaCafeSales,
            SeparateVitrinaCafeSales = separateVitrina,
            BillCount = payments.Select(p => p.BillId).Distinct().Count(),
            TotalCashIn = totalCash,
            TotalCard = totalCard,
            TotalTransfer = totalTransfer,
            TotalRappi = totalRappi,
            TotalOther = totalOther,
            TotalCashOutflows = totalOutflows,
            TotalCashInflows = totalInflows,
            NetCash = totalCash + totalInflows - totalOutflows,
            TotalOpeningFloat = totalOpeningFloat,
            TotalExpectedCash = totalExpectedCash,
            TotalCountedCash = totalCountedCash,
            TotalCashOverShort = totalCashOverShort,
            TotalPostCountAdjustment = totalPostCountAdjustment,
            RequiresOverShortAcknowledgement = totalCashOverShort != 0m,
            Shifts = shiftRollups,
            CashOutflows = outflows.Select(MapMovement).ToList(),
            CashInflows = inflows.Select(MapMovement).ToList(),
            Payments = payments,
        };
    }

    private static CashMovementDto MapMovement(CashMovement m) =>
        new()
        {
            Id = m.Id,
            MovementType = m.MovementType,
            Amount = m.Amount,
            Method = m.Method,
            Description = m.Description,
            PurchaseId = m.PurchaseId,
            ProviderId = m.ProviderId,
            ProviderName = m.Provider?.Name,
            IsCashDrawerPayment = m.IsCashDrawerPayment,
            OccurredAtUtc = m.OccurredAtUtc,
            IsVoided = m.VoidedAtUtc is not null,
            VoidedAtUtc = m.VoidedAtUtc,
            VoidReason = m.VoidReason,
        };

    private Guid ResolveTenantId()
    {
        if (_tenantContext.TenantId is { } tenantId && tenantId != Guid.Empty)
            return tenantId;
        throw new InvalidOperationException("Tenant context is not available.");
    }

    private Guid ResolveUserId()
    {
        if (_tenantContext.UserId is { } userId && userId != Guid.Empty)
            return userId;
        throw new InvalidOperationException("User context is not available.");
    }
}
