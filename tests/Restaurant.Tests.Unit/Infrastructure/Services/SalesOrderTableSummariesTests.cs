using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Moq;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Mapping;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Services;
using Restaurant.Tests.Unit.Support;

namespace Restaurant.Tests.Unit.Infrastructure.Services;

public sealed class SalesOrderTableSummariesTests
{
    [Fact]
    public async Task ListTableSummaries_with_duplicate_active_orders_returns_newest_without_throwing()
    {
        using var fx = new TenantDbFixture();
        var tableId = Guid.NewGuid();
        var olderOrderId = Guid.NewGuid();
        var newerOrderId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        fx.Db.DiningTables.Add(new DiningTable
        {
            Id = tableId,
            TenantId = fx.TenantId,
            Code = "M1",
            Capacity = 4,
            Status = ETableStatus.Busy,
            IsActive = true,
            Zone = "Salon",
        });

        fx.Db.SalesOrders.AddRange(
            new SalesOrder
            {
                Id = olderOrderId,
                TenantId = fx.TenantId,
                DiningTableId = tableId,
                Number = "SO-OLD",
                Status = SalesOrderStatus.Draft,
                OpenedAtUtc = now.AddMinutes(-30),
                Total = 10,
            },
            new SalesOrder
            {
                Id = newerOrderId,
                TenantId = fx.TenantId,
                DiningTableId = tableId,
                Number = "SO-NEW",
                Status = SalesOrderStatus.Open,
                OpenedAtUtc = now,
                Total = 25,
            });

        await fx.Db.SaveChangesAsync();

        var sut = CreateSut(fx);
        var summaries = await sut.ListTableSummariesAsync();

        var row = Assert.Single(summaries);
        Assert.Equal(tableId, row.TableId);
        Assert.Equal(newerOrderId, row.OpenOrderId);
        Assert.Equal("SO-NEW", row.OpenOrderNumber);
        Assert.Equal(25m, row.OpenOrderTotal);
    }

    [Fact]
    public async Task ListTableSummaries_ignores_paid_and_voided_siblings()
    {
        using var fx = new TenantDbFixture();
        var tableId = Guid.NewGuid();
        var activeId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        fx.Db.DiningTables.Add(new DiningTable
        {
            Id = tableId,
            TenantId = fx.TenantId,
            Code = "M2",
            Capacity = 2,
            Status = ETableStatus.Busy,
            IsActive = true,
        });

        fx.Db.SalesOrders.AddRange(
            new SalesOrder
            {
                Id = Guid.NewGuid(),
                TenantId = fx.TenantId,
                DiningTableId = tableId,
                Number = "SO-PAID",
                Status = SalesOrderStatus.Paid,
                OpenedAtUtc = now.AddHours(-2),
                ClosedAtUtc = now.AddHours(-1),
                Total = 99,
            },
            new SalesOrder
            {
                Id = Guid.NewGuid(),
                TenantId = fx.TenantId,
                DiningTableId = tableId,
                Number = "SO-VOID",
                Status = SalesOrderStatus.Voided,
                OpenedAtUtc = now.AddMinutes(-5),
                ClosedAtUtc = now.AddMinutes(-4),
                Total = 5,
            },
            new SalesOrder
            {
                Id = activeId,
                TenantId = fx.TenantId,
                DiningTableId = tableId,
                Number = "SO-ACTIVE",
                Status = SalesOrderStatus.Draft,
                OpenedAtUtc = now,
                Total = 12,
            });

        await fx.Db.SaveChangesAsync();

        var sut = CreateSut(fx);
        var summaries = await sut.ListTableSummariesAsync();

        var row = Assert.Single(summaries);
        Assert.Equal(activeId, row.OpenOrderId);
        Assert.Equal("SO-ACTIVE", row.OpenOrderNumber);
    }

    [Fact]
    public void IsOneOpenPerTableUniqueViolation_returns_false_for_unrelated_exception()
    {
        var ex = new DbUpdateException("save failed", new InvalidOperationException("not postgres"));
        Assert.False(SalesOrderService.IsOneOpenPerTableUniqueViolation(ex));
    }

    private static SalesOrderService CreateSut(TenantDbFixture fx)
    {
        var day = new Mock<IOperationalBusinessDayService>();
        day.Setup(d => d.ResolveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EffectiveOperationalDay(
                DateOnly.FromDateTime(DateTime.UtcNow),
                DateOnly.FromDateTime(DateTime.UtcNow),
                false,
                5,
                DailyClosureStatus.Open));

        var mapper = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<SalesOrderMappingProfile>();
            cfg.AddProfile<DiningTableMappingProfile>();
        }).CreateMapper();

        return new SalesOrderService(
            fx.Repository<SalesOrder>(),
            fx.Repository<SalesOrderLine>(),
            fx.Repository<SalesOrderLineExcludedIngredient>(),
            fx.Repository<DiningTable>(),
            fx.Repository<Product>(),
            fx.Repository<ProductIngredient>(),
            fx.UnitOfWork,
            mapper,
            Mock.Of<IInventoryAvailabilityService>(),
            Mock.Of<IKitchenTicketService>(),
            Mock.Of<IKitchenPrinterService>(),
            day.Object,
            fx.TenantContext,
            fx.Db,
            Mock.Of<ICustomerService>());
    }
}
