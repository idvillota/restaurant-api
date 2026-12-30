using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common;
using Restaurant.Application.Features.Cashier;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Common;

/// <summary>
/// Checkout payments recorded without a cashier shift (Administrator Gral. / Administrator).
/// </summary>
internal static class ShiftlessCheckoutPayments
{
    internal sealed record Row(
        Guid PaymentId,
        Guid BillId,
        string BillNumber,
        string? TableCodes,
        decimal Amount,
        PaymentMethod Method,
        string? ExternalReference,
        DateTime PaidAtUtc);

    internal static async Task<IReadOnlyList<Row>> ForBusinessDateAsync(
        ApplicationDbContext db,
        Guid tenantId,
        DateOnly businessDate,
        CancellationToken cancellationToken)
    {
        var timeZoneId = await db.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => t.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);
        var cutoffHour = await db.TenantSettings.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .Select(s => (int?)s.OperationalDayCutoffHour)
            .FirstOrDefaultAsync(cancellationToken) ?? 4;

        var rows = await db.Payments.AsNoTracking()
            .Where(p =>
                p.CashierShiftId == null
                && p.Status == PaymentStatus.Completed
                && p.BillId != null)
            .Join(
                db.Bills.AsNoTracking(),
                p => p.BillId,
                b => b.Id,
                (p, b) => new Row(
                    p.Id,
                    b.Id,
                    b.Number,
                    b.TableCodesSnapshot,
                    p.Amount,
                    p.Method,
                    p.ExternalReference,
                    p.PaidAtUtc))
            .ToListAsync(cancellationToken);

        return rows
            .Where(r =>
                BusinessDayCalculator.ResolveBusinessDate(r.PaidAtUtc, timeZoneId, cutoffHour)
                == businessDate)
            .OrderBy(r => r.PaidAtUtc)
            .ToList();
    }

    internal static ShiftPaymentLineDto ToLine(Row row) =>
        new()
        {
            PaymentId = row.PaymentId,
            BillId = row.BillId,
            BillNumber = row.BillNumber,
            TableCodes = row.TableCodes,
            Amount = row.Amount,
            Method = row.Method,
            ExternalReference = row.ExternalReference,
            PaidAtUtc = row.PaidAtUtc,
            CashierShiftId = null,
        };
}
