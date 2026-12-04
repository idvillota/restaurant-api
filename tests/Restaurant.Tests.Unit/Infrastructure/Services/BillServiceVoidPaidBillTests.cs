using Moq;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Sales.Bills;
using Restaurant.Application.Features.Sales.LunchTickets;
using Restaurant.Application.Features.Sales.SalesReceipts;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Services;
using Restaurant.Tests.Unit.Support;

namespace Restaurant.Tests.Unit.Infrastructure.Services;

public sealed class BillServiceVoidPaidBillTests
{
    private static (BillService Sut, Mock<IOperationalBusinessDayService> Day, Mock<ICashierShiftService> Shifts) CreateSut(
        TenantDbFixture fx,
        DateOnly businessDate)
    {
        var day = new Mock<IOperationalBusinessDayService>();
        day.Setup(d => d.ResolveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EffectiveOperationalDay(
                businessDate,
                businessDate,
                false,
                4,
                DailyClosureStatus.Open));

        var shifts = new Mock<ICashierShiftService>();
        shifts.Setup(s => s.RefreshClosedShiftExpectedCashAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var sut = new BillService(
            fx.Db,
            fx.TenantContext,
            fx.UnitOfWork,
            Mock.Of<IInventoryAvailabilityService>(),
            shifts.Object,
            Mock.Of<ISalesReceiptService>(),
            new LunchTicketBookletService(fx.Db, fx.TenantContext),
            day.Object);

        return (sut, day, shifts);
    }

    private static async Task<(Guid BillId, Guid ShiftId)> SeedPaidBillAsync(
        TenantDbFixture fx,
        DateOnly businessDate,
        BillStatus status = BillStatus.Paid)
    {
        var userId = Guid.NewGuid();
        fx.TenantContext.UserId = userId;

        var customerId = Guid.NewGuid();
        var shiftId = Guid.NewGuid();
        var billId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var paidAt = DateTime.UtcNow;

        fx.Db.Customers.Add(new Customer
        {
            Id = customerId,
            TenantId = fx.TenantId,
            Name = "Cliente",
            IsActive = true,
        });
        fx.Db.CashierShifts.Add(new CashierShift
        {
            Id = shiftId,
            TenantId = fx.TenantId,
            CashierUserId = userId,
            BusinessDate = businessDate,
            Status = CashierShiftStatus.Open,
            OpenedAtUtc = paidAt,
            OpeningFloat = 0m,
        });
        fx.Db.SalesOrders.Add(new SalesOrder
        {
            Id = orderId,
            TenantId = fx.TenantId,
            Number = "ORD-1",
            Status = SalesOrderStatus.Paid,
            OpenedAtUtc = paidAt,
            ClosedAtUtc = paidAt,
        });
        fx.Db.Bills.Add(new Bill
        {
            Id = billId,
            TenantId = fx.TenantId,
            CustomerId = customerId,
            Number = "BILL-1",
            Status = status,
            Total = 10_000m,
            IssuedAtUtc = paidAt,
            PaidAtUtc = paidAt,
            CashierShiftId = shiftId,
            DianConsecutiveNumber = 1,
            TableCodesSnapshot = "M1",
        });
        fx.Db.BillSalesOrders.Add(new BillSalesOrder
        {
            TenantId = fx.TenantId,
            BillId = billId,
            SalesOrderId = orderId,
        });
        fx.Db.Invoices.Add(new Invoice
        {
            Id = invoiceId,
            TenantId = fx.TenantId,
            BillId = billId,
            CustomerId = customerId,
            Number = "FAC-1",
            Status = InvoiceStatus.Paid,
            Total = 10_000m,
            IssuedAtUtc = paidAt,
        });
        fx.Db.Payments.Add(new Payment
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            BillId = billId,
            InvoiceId = invoiceId,
            Amount = 10_000m,
            Method = PaymentMethod.Cash,
            Status = PaymentStatus.Completed,
            PaidAtUtc = paidAt,
            CashierShiftId = shiftId,
        });
        await fx.Db.SaveChangesAsync();
        return (billId, shiftId);
    }

    [Fact]
    public async Task VoidPaidBillAsync_voids_bill_payments_invoice_and_order_same_day()
    {
        using var fx = new TenantDbFixture();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (sut, _, _) = CreateSut(fx, today);
        var (billId, _) = await SeedPaidBillAsync(fx, today);

        var result = await sut.VoidPaidBillAsync(billId, new VoidPaidBillDto { Reason = "Error de cobro" });

        Assert.Equal(BillStatus.Voided, result.Status);
        Assert.Equal("Error de cobro", result.VoidReason);

        var bill = await fx.Db.Bills.FindAsync(billId);
        Assert.NotNull(bill);
        Assert.Equal(BillStatus.Voided, bill!.Status);
        Assert.NotNull(bill.VoidedAtUtc);
        Assert.Equal("Error de cobro", bill.VoidReason);

        var payment = Assert.Single(fx.Db.Payments.Where(p => p.BillId == billId));
        Assert.Equal(PaymentStatus.Refunded, payment.Status);

        var invoice = Assert.Single(fx.Db.Invoices.Where(i => i.BillId == billId));
        Assert.Equal(InvoiceStatus.Voided, invoice.Status);

        var order = Assert.Single(fx.Db.SalesOrders);
        Assert.Equal(SalesOrderStatus.Voided, order.Status);
    }

    [Fact]
    public async Task VoidPaidBillAsync_rejects_other_operational_day()
    {
        using var fx = new TenantDbFixture();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (sut, _, _) = CreateSut(fx, today);
        var (billId, _) = await SeedPaidBillAsync(fx, today.AddDays(-1));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.VoidPaidBillAsync(billId, new VoidPaidBillDto()));

        Assert.Contains("día operativo actual", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task VoidPaidBillAsync_rejects_already_voided()
    {
        using var fx = new TenantDbFixture();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (sut, _, _) = CreateSut(fx, today);
        var (billId, _) = await SeedPaidBillAsync(fx, today, BillStatus.Voided);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.VoidPaidBillAsync(billId, new VoidPaidBillDto()));

        Assert.Contains("ya está anulada", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ListPaidBillsAsync_includes_voided_with_status()
    {
        using var fx = new TenantDbFixture();
        var today = new DateOnly(2024, 6, 15);
        var (sut, _, _) = CreateSut(fx, today);

        var customerId = Guid.NewGuid();
        fx.Db.Customers.Add(new Customer
        {
            Id = customerId,
            TenantId = fx.TenantId,
            Name = "Cliente",
            IsActive = true,
        });
        var paidAt = new DateTime(2024, 6, 15, 19, 0, 0, DateTimeKind.Utc);
        fx.Db.Bills.Add(new Bill
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            CustomerId = customerId,
            Number = "BILL-V",
            Status = BillStatus.Voided,
            Total = 5_000m,
            IssuedAtUtc = paidAt,
            PaidAtUtc = paidAt,
            DianConsecutiveNumber = 3,
            VoidReason = "Duplicada",
        });
        await fx.Db.SaveChangesAsync();

        var rows = await sut.ListPaidBillsAsync(today, today);
        var row = Assert.Single(rows);
        Assert.Equal(BillStatus.Voided, row.Status);
        Assert.Equal("Duplicada", row.VoidReason);
    }
}
