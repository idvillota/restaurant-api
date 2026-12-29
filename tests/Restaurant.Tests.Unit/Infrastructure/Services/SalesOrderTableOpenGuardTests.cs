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

public sealed class SalesOrderTableOpenGuardTests
{
    [Fact]
    public async Task StartOrderForTable_returns_the_existing_open_order()
    {
        using var fx = new TenantDbFixture();
        var tableId = await SeedAvailableTableAsync(fx);
        var sut = CreateSut(fx);

        var first = await sut.StartOrderForTableAsync(tableId);
        var second = await sut.StartOrderForTableAsync(tableId);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, await fx.Db.SalesOrders.CountAsync(o =>
            o.DiningTableId == tableId &&
            (o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Open)));
    }

    [Fact]
    public async Task ListTableSummaries_does_not_fail_when_a_table_has_two_open_orders()
    {
        using var fx = new TenantDbFixture();
        var tableId = await SeedAvailableTableAsync(fx);
        var olderId = Guid.NewGuid();
        var newerId = Guid.NewGuid();
        fx.Db.SalesOrders.AddRange(
            new SalesOrder
            {
                Id = olderId,
                TenantId = fx.TenantId,
                DiningTableId = tableId,
                Number = "T-OLD",
                Status = SalesOrderStatus.Open,
                OpenedAtUtc = DateTime.UtcNow.AddMinutes(-10),
                Total = 12000,
            },
            new SalesOrder
            {
                Id = newerId,
                TenantId = fx.TenantId,
                DiningTableId = tableId,
                Number = "T-NEW",
                Status = SalesOrderStatus.Draft,
                OpenedAtUtc = DateTime.UtcNow,
                Total = 0,
            });
        await fx.Db.SaveChangesAsync();
        var sut = CreateSut(fx);

        var summaries = await sut.ListTableSummariesAsync();

        var table = Assert.Single(summaries);
        Assert.Equal(tableId, table.TableId);
        Assert.Equal(olderId, table.OpenOrderId);
        Assert.Equal("T-OLD", table.OpenOrderNumber);
        Assert.Equal(12000, table.OpenOrderTotal);
    }

    private static async Task<Guid> SeedAvailableTableAsync(TenantDbFixture fx)
    {
        var tableId = Guid.NewGuid();
        fx.Db.DiningTables.Add(new DiningTable
        {
            Id = tableId,
            TenantId = fx.TenantId,
            Code = "M-03",
            Capacity = 4,
            Status = ETableStatus.Available,
            IsActive = true,
        });
        await fx.Db.SaveChangesAsync();
        return tableId;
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
