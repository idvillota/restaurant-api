using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common;
using Restaurant.Application.Features.Cashier;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Common;

internal sealed class DailyCloseReadinessResult
{
    public bool CanClose { get; init; }
    public IReadOnlyList<string> Blockers { get; init; } = [];
    public IReadOnlyList<DailyClosureBusyTableDto> BusyTables { get; init; } = [];
    public IReadOnlyList<DailyClosureOpenOrderDto> OpenOrders { get; init; } = [];
    public DateOnly? PendingPriorBusinessDate { get; init; }
    public bool RequirePriorDayCloseBeforeNewShift { get; init; }
}

internal static class DailyCloseReadiness
{
    internal static async Task<DailyCloseReadinessResult> EvaluateAsync(
        ApplicationDbContext db,
        Guid tenantId,
        DateOnly businessDate,
        DateOnly currentOperationalDate,
        CancellationToken cancellationToken)
    {
        var blockers = new List<string>();
        var requirePriorClose = await PriorOperationalDayCloseGate.IsEnabledAsync(
            db, tenantId, cancellationToken);
        var pendingPrior = requirePriorClose
            ? await PriorOperationalDayCloseGate.FindBlockingDateAsync(
                db, tenantId, businessDate, cancellationToken)
            : null;

        var alreadyClosed = await db.DailyClosures.AsNoTracking().AnyAsync(
            c =>
                c.TenantId == tenantId
                && c.BusinessDate == businessDate
                && c.Status == DailyClosureStatus.Closed,
            cancellationToken);
        if (alreadyClosed)
            blockers.Add("Este día operativo ya está cerrado.");

        if (businessDate > currentOperationalDate)
            blockers.Add("No se puede cerrar un día operativo futuro.");

        var openShiftCount = await db.CashierShifts.CountAsync(
            s =>
                s.TenantId == tenantId
                && s.BusinessDate == businessDate
                && s.Status == CashierShiftStatus.Open,
            cancellationToken);
        if (openShiftCount > 0)
            blockers.Add("Cierre todos los turnos de caja antes de cerrar el día.");

        if (pendingPrior is { } prior)
            blockers.Add(
                $"Debe cerrar primero el día operativo {prior:yyyy-MM-dd}.");

        var applyLiveFloorCheck = await ShouldApplyLiveFloorCheckAsync(
            db, tenantId, businessDate, currentOperationalDate, cancellationToken);

        IReadOnlyList<DailyClosureBusyTableDto> busyTables = [];
        if (applyLiveFloorCheck)
        {
            busyTables = await db.DiningTables.AsNoTracking()
                .Where(t => t.TenantId == tenantId && t.IsActive && t.Status == ETableStatus.Busy)
                .OrderBy(t => t.IsDeliverySlot)
                .ThenBy(t => t.Code)
                .Select(t => new DailyClosureBusyTableDto
                {
                    Id = t.Id,
                    Code = t.Code,
                    IsDeliverySlot = t.IsDeliverySlot,
                })
                .ToListAsync(cancellationToken);

            if (busyTables.Any(t => !t.IsDeliverySlot))
                blockers.Add("Todas las mesas del salón deben estar libres para cerrar el día.");
            if (busyTables.Any(t => t.IsDeliverySlot))
                blockers.Add("Hay domicilios abiertos. Ciérrelos o cóbrelos antes del cierre diario.");
        }

        var openOrders = await LoadUnpaidOrdersAsync(
            db,
            tenantId,
            businessDate,
            currentOperationalDate,
            applyLiveFloorCheck,
            cancellationToken);

        if (openOrders.Any(o => o.IsSalon))
            blockers.Add(
                "Hay pedidos de salón pendientes. Cóbreles o cancele los borradores antes del cierre diario.");
        if (openOrders.Any(o => o.IsCounterPickup))
            blockers.Add("Hay pedidos de mostrador abiertos. Ciérrelos o cóbrelos antes del cierre diario.");
        if (openOrders.Any(o => o.IsDelivery) && !busyTables.Any(t => t.IsDeliverySlot))
            blockers.Add("Hay domicilios abiertos. Ciérrelos o cóbrelos antes del cierre diario.");
        if (openOrders.Any(o => o.IsDraft))
            blockers.Add("Cancele los pedidos en borrador abandonados antes del cierre diario.");

        return new DailyCloseReadinessResult
        {
            CanClose = blockers.Count == 0,
            Blockers = blockers,
            BusyTables = busyTables,
            OpenOrders = openOrders,
            PendingPriorBusinessDate = pendingPrior,
            RequirePriorDayCloseBeforeNewShift = requirePriorClose,
        };
    }

    internal static string FirstBlockerOrDefault(DailyCloseReadinessResult result) =>
        result.Blockers.FirstOrDefault() ?? "No se puede cerrar el día operativo.";

    private static async Task<IReadOnlyList<DailyClosureOpenOrderDto>> LoadUnpaidOrdersAsync(
        ApplicationDbContext db,
        Guid tenantId,
        DateOnly businessDate,
        DateOnly currentOperationalDate,
        bool applyLiveFloorCheck,
        CancellationToken cancellationToken)
    {
        if (businessDate > currentOperationalDate)
            return [];

        var rows = await db.SalesOrders.AsNoTracking()
            .Where(o =>
                o.TenantId == tenantId
                && (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open))
            .OrderBy(o => o.OpenedAtUtc)
            .Select(o => new
            {
                o.Id,
                o.Number,
                o.IsDelivery,
                o.IsCounterPickup,
                o.DiningTableId,
                o.Status,
                o.OpenedAtUtc,
            })
            .ToListAsync(cancellationToken);

        if (!applyLiveFloorCheck && businessDate < currentOperationalDate)
        {
            var timeZoneId = await db.Tenants.AsNoTracking()
                .Where(t => t.Id == tenantId)
                .Select(t => t.TimeZoneId)
                .FirstOrDefaultAsync(cancellationToken);
            var cutoffHour = await db.TenantSettings.AsNoTracking()
                .Where(s => s.TenantId == tenantId)
                .Select(s => (int?)s.OperationalDayCutoffHour)
                .FirstOrDefaultAsync(cancellationToken) ?? 4;

            rows = rows
                .Where(o =>
                    BusinessDayCalculator.ResolveBusinessDate(o.OpenedAtUtc, timeZoneId, cutoffHour)
                    == businessDate)
                .ToList();
        }

        return rows
            .Select(o => new DailyClosureOpenOrderDto
            {
                Id = o.Id,
                Number = o.Number,
                IsDelivery = o.IsDelivery,
                IsCounterPickup = o.IsCounterPickup,
                IsSalon = !o.IsDelivery && !o.IsCounterPickup,
                IsDraft = o.Status == SalesOrderStatus.Draft,
            })
            .ToList();
    }

    private static async Task<bool> ShouldApplyLiveFloorCheckAsync(
        ApplicationDbContext db,
        Guid tenantId,
        DateOnly businessDate,
        DateOnly currentOperationalDate,
        CancellationToken cancellationToken)
    {
        if (businessDate == currentOperationalDate)
            return true;

        if (businessDate > currentOperationalDate)
            return false;

        var currentDayHasShifts = await db.CashierShifts.AsNoTracking().AnyAsync(
            s => s.TenantId == tenantId && s.BusinessDate == currentOperationalDate,
            cancellationToken);
        return !currentDayHasShifts;
    }
}
