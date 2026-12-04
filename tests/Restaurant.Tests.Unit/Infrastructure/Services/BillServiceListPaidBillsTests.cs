using Moq;
using Restaurant.Application.Common;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Sales.LunchTickets;
using Restaurant.Application.Features.Sales.SalesReceipts;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Services;
using Restaurant.Tests.Unit.Support;

namespace Restaurant.Tests.Unit.Infrastructure.Services;

public sealed class BillServiceListPaidBillsTests
{
    private static BillService CreateSut(TenantDbFixture fx) =>
        new(
            fx.Db,
            fx.TenantContext,
            fx.UnitOfWork,
            Mock.Of<IInventoryAvailabilityService>(),
            Mock.Of<ICashierShiftService>(),
            Mock.Of<ISalesReceiptService>(),
            Mock.Of<ILunchTicketBookletService>(),
            Mock.Of<IOperationalBusinessDayService>());

    [Fact]
    public async Task ListPaidBillsAsync_filters_by_bogota_date_range_and_formats_methods()
    {
        using var fx = new TenantDbFixture();
        var sut = CreateSut(fx);

        var customerId = Guid.NewGuid();
        fx.Db.Customers.Add(new Customer
        {
            Id = customerId,
            TenantId = fx.TenantId,
            Name = "Cliente",
            IsActive = true,
        });

        var inRange = Guid.NewGuid();
        var outOfRange = Guid.NewGuid();
        var unpaid = Guid.NewGuid();
        // 2024-06-15 14:00 Bogotá = 19:00 UTC
        var paidInRange = new DateTime(2024, 6, 15, 19, 0, 0, DateTimeKind.Utc);
        var paidOutside = new DateTime(2024, 6, 10, 19, 0, 0, DateTimeKind.Utc);

        fx.Db.Bills.AddRange(
            new Bill
            {
                Id = inRange,
                TenantId = fx.TenantId,
                CustomerId = customerId,
                Number = "BILL-IN",
                Status = BillStatus.Paid,
                Total = 50_000m,
                IssuedAtUtc = paidInRange,
                PaidAtUtc = paidInRange,
                DianConsecutiveNumber = 12,
                TableCodesSnapshot = "M1",
                ReceiptPdfRelativePath = "receipts/t/a.pdf",
            },
            new Bill
            {
                Id = outOfRange,
                TenantId = fx.TenantId,
                CustomerId = customerId,
                Number = "BILL-OUT",
                Status = BillStatus.Paid,
                Total = 10_000m,
                IssuedAtUtc = paidOutside,
                PaidAtUtc = paidOutside,
                DianConsecutiveNumber = 11,
            },
            new Bill
            {
                Id = unpaid,
                TenantId = fx.TenantId,
                CustomerId = customerId,
                Number = "BILL-OPEN",
                Status = BillStatus.Issued,
                Total = 20_000m,
                IssuedAtUtc = paidInRange,
            });

        fx.Db.Payments.AddRange(
            new Payment
            {
                Id = Guid.NewGuid(),
                TenantId = fx.TenantId,
                BillId = inRange,
                Amount = 30_000m,
                Method = PaymentMethod.Cash,
                Status = PaymentStatus.Completed,
                PaidAtUtc = paidInRange,
            },
            new Payment
            {
                Id = Guid.NewGuid(),
                TenantId = fx.TenantId,
                BillId = inRange,
                Amount = 20_000m,
                Method = PaymentMethod.Card,
                Status = PaymentStatus.Completed,
                PaidAtUtc = paidInRange,
            });
        await fx.Db.SaveChangesAsync();

        var rows = await sut.ListPaidBillsAsync(
            new DateOnly(2024, 6, 15),
            new DateOnly(2024, 6, 15));

        var row = Assert.Single(rows);
        Assert.Equal(inRange, row.Id);
        Assert.Equal("BILL-IN", row.Number);
        Assert.Equal(50_000m, row.Total);
        Assert.Equal("M1", row.TableCodes);
        Assert.True(row.HasReceiptPdf);
        Assert.Equal("Efectivo + Tarjeta", row.PaymentMethodsLabel);
    }

    [Fact]
    public async Task ListPaidBillsAsync_rejects_inverted_range()
    {
        using var fx = new TenantDbFixture();
        var sut = CreateSut(fx);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.ListPaidBillsAsync(new DateOnly(2024, 6, 16), new DateOnly(2024, 6, 15)));

        Assert.Contains("fecha inicial", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
