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
