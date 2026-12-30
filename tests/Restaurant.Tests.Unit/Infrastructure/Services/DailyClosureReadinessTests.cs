using Microsoft.EntityFrameworkCore;
using Restaurant.Application.Common;
using Restaurant.Application.Features.Cashier;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Services;
using Restaurant.Tests.Unit.Support;

namespace Restaurant.Tests.Unit.Infrastructure.Services;

public sealed class DailyClosureReadinessTests
{
    [Fact]
    public async Task CloseDailyAsync_rejects_busy_salon_table()
    {
        using var fx = await SeedAsync();
        fx.Db.DiningTables.Add(new DiningTable
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            Code = "T-01",
            Capacity = 4,
            Status = ETableStatus.Busy,
            IsActive = true,
        });
        await fx.Db.SaveChangesAsync();

        var (dailyClosure, businessDate) = CreateSut(fx);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dailyClosure.CloseDailyAsync(businessDate, new CloseDailyClosureDto()));
        Assert.Contains("mesas", error.Message, StringComparison.OrdinalIgnoreCase);

        var report = await dailyClosure.GetDailyReportAsync(businessDate);
        Assert.False(report.CanClose);
        Assert.Contains(report.BusyTables, t => t.Code == "T-01" && !t.IsDeliverySlot);
    }

    [Fact]
    public async Task CloseDailyAsync_allows_reserved_table()
    {
        using var fx = await SeedAsync();
        fx.Db.DiningTables.Add(new DiningTable
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            Code = "T-02",
            Capacity = 2,
            Status = ETableStatus.Reserved,
            IsActive = true,
        });
        await fx.Db.SaveChangesAsync();

        var (dailyClosure, businessDate) = CreateSut(fx);
        var report = await dailyClosure.CloseDailyAsync(businessDate, new CloseDailyClosureDto());
        Assert.Equal(DailyClosureStatus.Closed, report.Closure.Status);
    }

    [Fact]
    public async Task GetDailyReportAsync_includes_checkout_without_cashier_shift()
    {
        using var fx = await SeedAsync();
        var customerId = Guid.NewGuid();
        var billId = Guid.NewGuid();
        var paidAt = DateTime.UtcNow;
        fx.Db.Customers.Add(new Customer
        {
            Id = customerId,
            TenantId = fx.TenantId,
            Name = "Cliente",
            IsActive = true,
        });
        fx.Db.Bills.Add(new Bill
        {
            Id = billId,
            TenantId = fx.TenantId,
            CustomerId = customerId,
            Number = "ADM-1",
            Status = BillStatus.Paid,
            Total = 12_000m,
            IssuedAtUtc = paidAt,
            PaidAtUtc = paidAt,
            CashierShiftId = null,
            DianConsecutiveNumber = 1,
        });
        fx.Db.Payments.Add(new Payment
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            BillId = billId,
            Amount = 12_000m,
            Method = PaymentMethod.Cash,
            Status = PaymentStatus.Completed,
            PaidAtUtc = paidAt,
            CashierShiftId = null,
        });
        await fx.Db.SaveChangesAsync();

        var (dailyClosure, _) = CreateSut(fx);
        var report = await dailyClosure.GetDailyReportAsync(
            BusinessDayCalculator.ResolveBusinessDate(paidAt, "UTC", 4));

        Assert.Equal(12_000m, report.TotalSales);
        Assert.Equal(12_000m, report.TotalCashIn);
        Assert.Contains(report.Payments, p => p.BillNumber == "ADM-1" && p.CashierShiftId is null);
    }

    [Fact]
    public async Task CloseDailyAsync_rejects_draft_counter_order()
    {
        using var fx = await SeedAsync();
        fx.Db.SalesOrders.Add(new SalesOrder
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            Number = "M-DRAFT",
            Status = SalesOrderStatus.Draft,
            IsCounterPickup = true,
            OpenedAtUtc = DateTime.UtcNow,
        });
        await fx.Db.SaveChangesAsync();

        var (dailyClosure, businessDate) = CreateSut(fx);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dailyClosure.CloseDailyAsync(businessDate, new CloseDailyClosureDto()));
        Assert.Contains("mostrador", error.Message, StringComparison.OrdinalIgnoreCase);

        var report = await dailyClosure.GetDailyReportAsync(businessDate);
        Assert.Contains(report.OpenOrders, o => o.Number == "M-DRAFT" && o.IsDraft);
    }

    [Fact]
    public async Task CloseDailyAsync_rejects_open_salon_order_even_if_table_is_inactive()
    {
        using var fx = await SeedAsync();
        var tableId = Guid.NewGuid();
        fx.Db.DiningTables.Add(new DiningTable
        {
            Id = tableId,
            TenantId = fx.TenantId,
            Code = "T-09",
            Capacity = 4,
            Status = ETableStatus.Busy,
            IsActive = false,
        });
        fx.Db.SalesOrders.Add(new SalesOrder
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            DiningTableId = tableId,
            Number = "S-1",
            Status = SalesOrderStatus.Open,
            OpenedAtUtc = DateTime.UtcNow,
        });
        await fx.Db.SaveChangesAsync();

        var (dailyClosure, businessDate) = CreateSut(fx);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dailyClosure.CloseDailyAsync(businessDate, new CloseDailyClosureDto()));
        Assert.Contains("salón", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CloseDailyAsync_prior_day_ignores_todays_busy_table_but_blocks_yesterdays_unpaid_order()
    {
        using var fx = await SeedAsync();
        var operationalDay = new OperationalBusinessDayService(fx.Db, fx.TenantContext);
        var today = (await operationalDay.ResolveAsync()).BusinessDate;
        var prior = today.AddDays(-1);

        fx.Db.CashierShifts.Add(new CashierShift
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            CashierUserId = fx.TenantContext.UserId!.Value,
            Status = CashierShiftStatus.Closed,
            BusinessDate = prior,
            OpenedAtUtc = DateTime.UtcNow.AddDays(-1),
            ClosedAtUtc = DateTime.UtcNow.AddHours(-10),
            OpeningFloat = 0m,
            ExpectedCash = 0m,
            CountedCash = 0m,
        });
        fx.Db.CashierShifts.Add(new CashierShift
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            CashierUserId = fx.TenantContext.UserId!.Value,
            Status = CashierShiftStatus.Open,
            BusinessDate = today,
            OpenedAtUtc = DateTime.UtcNow,
            OpeningFloat = 0m,
        });
        fx.Db.DiningTables.Add(new DiningTable
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            Code = "T-TODAY",
            Capacity = 4,
            Status = ETableStatus.Busy,
            IsActive = true,
        });
        await fx.Db.SaveChangesAsync();

        var dailyClosure = new DailyClosureService(
            fx.Db, fx.TenantContext, new NoopPlanillaPdfService(), operationalDay);
        var closed = await dailyClosure.CloseDailyAsync(prior, new CloseDailyClosureDto());
        Assert.Equal(DailyClosureStatus.Closed, closed.Closure.Status);

        fx.Db.SalesOrders.Add(new SalesOrder
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            Number = "Y-1",
            Status = SalesOrderStatus.Open,
            IsCounterPickup = true,
            OpenedAtUtc = DateTime.UtcNow.AddDays(-1),
        });
        await fx.Db.SaveChangesAsync();

        // Re-open is out of scope; assert readiness on a fresh prior date instead.
        var yesterdayStillOpen = prior.AddDays(-1);
        fx.Db.CashierShifts.Add(new CashierShift
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            CashierUserId = fx.TenantContext.UserId!.Value,
            Status = CashierShiftStatus.Closed,
            BusinessDate = yesterdayStillOpen,
            OpenedAtUtc = DateTime.UtcNow.AddDays(-2),
            ClosedAtUtc = DateTime.UtcNow.AddDays(-2).AddHours(8),
            OpeningFloat = 0m,
            ExpectedCash = 0m,
            CountedCash = 0m,
        });
        fx.Db.SalesOrders.Add(new SalesOrder
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            Number = "Y-2",
            Status = SalesOrderStatus.Draft,
            IsCounterPickup = true,
            OpenedAtUtc = DateTime.UtcNow.AddDays(-2),
        });
        await fx.Db.SaveChangesAsync();

        var report = await dailyClosure.GetDailyReportAsync(yesterdayStillOpen);
        Assert.False(report.CanClose);
        Assert.Contains(report.OpenOrders, o => o.Number == "Y-2");
        Assert.DoesNotContain(report.BusyTables, t => t.Code == "T-TODAY");
    }

    [Fact]
    public async Task CloseDailyAsync_requires_over_short_acknowledgement()
    {
        using var fx = await SeedAsync();
        fx.Db.CashierShifts.Add(new CashierShift
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            CashierUserId = fx.TenantContext.UserId!.Value,
            Status = CashierShiftStatus.Closed,
            BusinessDate = BusinessDayCalculator.ResolveBusinessDate(DateTime.UtcNow, "UTC", 4),
            OpenedAtUtc = DateTime.UtcNow.AddHours(-4),
            ClosedAtUtc = DateTime.UtcNow.AddMinutes(-10),
            OpeningFloat = 50m,
            ExpectedCash = 50m,
            CountedCash = 40m,
        });
        await fx.Db.SaveChangesAsync();

        var (dailyClosure, businessDate) = CreateSut(fx);
        var report = await dailyClosure.GetDailyReportAsync(businessDate);
        Assert.True(report.RequiresOverShortAcknowledgement);
        Assert.Equal(-10m, report.TotalCashOverShort);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dailyClosure.CloseDailyAsync(businessDate, new CloseDailyClosureDto()));
        Assert.Contains("diferencia de caja", error.Message, StringComparison.OrdinalIgnoreCase);

        var closed = await dailyClosure.CloseDailyAsync(
            businessDate,
            new CloseDailyClosureDto { AcknowledgeOverShort = true });
        Assert.Equal(DailyClosureStatus.Closed, closed.Closure.Status);
    }

    [Fact]
    public async Task CloseDailyAsync_rejects_open_counter_order()
    {
        using var fx = await SeedAsync();
        fx.Db.SalesOrders.Add(new SalesOrder
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            Number = "M-1",
            Status = SalesOrderStatus.Open,
            IsCounterPickup = true,
            OpenedAtUtc = DateTime.UtcNow,
        });
        await fx.Db.SaveChangesAsync();

        var (dailyClosure, businessDate) = CreateSut(fx);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dailyClosure.CloseDailyAsync(businessDate, new CloseDailyClosureDto()));
        Assert.Contains("mostrador", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CloseDailyAsync_rejects_later_day_when_prior_day_setting_is_on()
    {
        using var fx = await SeedAsync();
        var settings = await fx.Db.TenantSettings.SingleAsync();
        settings.RequirePriorDayCloseBeforeNewShift = true;
        var operationalDay = new OperationalBusinessDayService(fx.Db, fx.TenantContext);
        var today = (await operationalDay.ResolveAsync()).BusinessDate;
        fx.Db.CashierShifts.Add(new CashierShift
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            CashierUserId = fx.TenantContext.UserId!.Value,
            Status = CashierShiftStatus.Closed,
            BusinessDate = today.AddDays(-1),
            OpenedAtUtc = DateTime.UtcNow.AddDays(-1),
            ClosedAtUtc = DateTime.UtcNow.AddHours(-10),
            OpeningFloat = 0m,
            ExpectedCash = 0m,
            CountedCash = 0m,
        });
        await fx.Db.SaveChangesAsync();

        var dailyClosure = new DailyClosureService(
            fx.Db, fx.TenantContext, new NoopPlanillaPdfService(), operationalDay);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dailyClosure.CloseDailyAsync(today, new CloseDailyClosureDto()));
        Assert.Contains(today.AddDays(-1).ToString("yyyy-MM-dd"), error.Message);
    }

    private static async Task<TenantDbFixture> SeedAsync()
    {
        var fx = new TenantDbFixture();
        var userId = Guid.NewGuid();
        fx.TenantContext.UserId = userId;
        await fx.Db.Tenants.AddAsync(new Tenant
        {
            Id = fx.TenantId,
            Name = "Test",
            Slug = "test",
            TimeZoneId = "UTC",
            IsActive = true,
        });
        await fx.Db.Users.AddAsync(new User
        {
            Id = userId,
            Email = "manager@test.local",
            NormalizedEmail = "MANAGER@TEST.LOCAL",
            PasswordHash = "hash",
        });
        await fx.Db.TenantSettings.AddAsync(new TenantSettings
        {
            TenantId = fx.TenantId,
            MaxDiscountPercent = 10m,
            OperationalDayCutoffHour = 4,
        });
        await fx.Db.SaveChangesAsync();
        return fx;
    }

    private static (DailyClosureService Sut, DateOnly BusinessDate) CreateSut(TenantDbFixture fx)
    {
        var operationalDay = new OperationalBusinessDayService(fx.Db, fx.TenantContext);
        var businessDate = BusinessDayCalculator.ResolveBusinessDate(DateTime.UtcNow, "UTC", 4);
        var sut = new DailyClosureService(
            fx.Db, fx.TenantContext, new NoopPlanillaPdfService(), operationalDay);
        return (sut, businessDate);
    }
}
