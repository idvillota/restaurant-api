using AutoMapper;
using Moq;
using Restaurant.Application.Common;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Inventory.ProductProductions;
using Restaurant.Application.Mapping;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Persistence;
using Restaurant.Infrastructure.Services;
using Restaurant.Tests.Unit.Support;

namespace Restaurant.Tests.Unit.Infrastructure.Services;

public sealed class ProductProductionDocumentServiceTests
{
    [Fact]
    public async Task CreateAsync_adds_stock_additively()
    {
        using var fx = new TenantDbFixture();
        var typeId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        fx.Db.TenantSettings.Add(
            new TenantSettings
            {
                TenantId = fx.TenantId,
                InventoryEnabled = false,
                StockControlMode = StockControlMode.ProductUnits,
            });
        fx.Db.Users.Add(
            new User
            {
                Id = userId,
                Email = "chef@test.local",
                PasswordHash = "x",
            });
        fx.Db.ProductTypes.Add(
            new ProductType { Id = typeId, TenantId = fx.TenantId, Name = "Food", IsActive = true });
        fx.Db.Products.Add(
            new Product
            {
                Id = productId,
                TenantId = fx.TenantId,
                ProductTypeId = typeId,
                Name = "Sancocho",
                CompositionType = EProductType.Prepared,
                UnitPrice = 18m,
                StockQuantity = 10m,
                IsActive = true,
            });
        await fx.Db.SaveChangesAsync();

        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(t => t.TenantId).Returns(fx.TenantId);
        tenant.SetupGet(t => t.UserId).Returns(userId);

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<ProductProductionDocumentMappingProfile>())
            .CreateMapper();
        var uow = new UnitOfWork(fx.Db);
        var sut = new ProductProductionDocumentService(
            new Repository<ProductProductionDocument>(fx.Db),
            new Repository<ProductProductionLine>(fx.Db),
            new Repository<Product>(fx.Db),
            tenant.Object,
            uow,
            mapper,
            fx.Db);

        await sut.CreateAsync(
            new CreateProductProductionDocumentDto
            {
                DocumentNumber = "PROD-1",
                Lines = [new CreateProductProductionLineDto { ProductId = productId, Quantity = 20m }],
            });

        await sut.CreateAsync(
            new CreateProductProductionDocumentDto
            {
                DocumentNumber = "PROD-2",
                Lines = [new CreateProductProductionLineDto { ProductId = productId, Quantity = 5m }],
            });

        var product = await fx.Db.Products.FindAsync(productId);
        Assert.NotNull(product);
        Assert.Equal(35m, product!.StockQuantity);

        var docs = fx.Db.ProductProductionDocuments.ToList();
        Assert.Equal(2, docs.Count);
    }

    [Fact]
    public async Task CreateAsync_assigns_PROD_number_when_document_number_blank()
    {
        using var fx = new TenantDbFixture();
        var typeId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        fx.Db.TenantSettings.Add(
            new TenantSettings
            {
                TenantId = fx.TenantId,
                InventoryEnabled = false,
                StockControlMode = StockControlMode.ProductUnits,
            });
        fx.Db.Users.Add(
            new User
            {
                Id = userId,
                Email = "chef@test.local",
                PasswordHash = "x",
            });
        fx.Db.ProductTypes.Add(
            new ProductType { Id = typeId, TenantId = fx.TenantId, Name = "Food", IsActive = true });
        fx.Db.Products.Add(
            new Product
            {
                Id = productId,
                TenantId = fx.TenantId,
                ProductTypeId = typeId,
                Name = "Arepa",
                CompositionType = EProductType.Prepared,
                UnitPrice = 5m,
                StockQuantity = 0m,
                IsActive = true,
            });
        await fx.Db.SaveChangesAsync();

        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(t => t.TenantId).Returns(fx.TenantId);
        tenant.SetupGet(t => t.UserId).Returns(userId);

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<ProductProductionDocumentMappingProfile>())
            .CreateMapper();
        var sut = new ProductProductionDocumentService(
            new Repository<ProductProductionDocument>(fx.Db),
            new Repository<ProductProductionLine>(fx.Db),
            new Repository<Product>(fx.Db),
            tenant.Object,
            new UnitOfWork(fx.Db),
            mapper,
            fx.Db);

        var suggested = await sut.SuggestNextDocumentNumberAsync();
        Assert.StartsWith("PROD-", suggested);
        Assert.Matches(@"^PROD-\d{8}-\d{4}$", suggested);

        var created = await sut.CreateAsync(
            new CreateProductProductionDocumentDto
            {
                DocumentNumber = "  ",
                Lines = [new CreateProductProductionLineDto { ProductId = productId, Quantity = 3m }],
            });

        Assert.Matches(@"^PROD-\d{8}-\d{4}$", created.DocumentNumber);

        var second = await sut.CreateAsync(
            new CreateProductProductionDocumentDto
            {
                DocumentNumber = "",
                Lines = [new CreateProductProductionLineDto { ProductId = productId, Quantity = 1m }],
            });

        Assert.NotEqual(created.DocumentNumber, second.DocumentNumber);
        Assert.Matches(@"^PROD-\d{8}-\d{4}$", second.DocumentNumber);
    }

    [Fact]
    public async Task ListAsync_filters_by_bogota_calendar_days_including_both_ends()
    {
        using var fx = new TenantDbFixture();
        var userId = Guid.NewGuid();
        fx.Db.Users.Add(new User { Id = userId, Email = "chef@test.local", PasswordHash = "x" });
        var day = new DateOnly(2026, 11, 28);
        var start = ColombiaTime.StartOfDayUtc(day);
        fx.Db.ProductProductionDocuments.AddRange(
            Doc(fx.TenantId, userId, "early", start.AddMinutes(-30)),
            Doc(fx.TenantId, userId, "morning", start.AddHours(8)),
            Doc(fx.TenantId, userId, "late", start.AddDays(1).AddMinutes(-30)),
            Doc(fx.TenantId, userId, "next", start.AddDays(1)));
        await fx.Db.SaveChangesAsync();
        var sut = CreateSut(fx, userId);

        var both = await sut.ListAsync(Query("2026-11-28", "2026-11-28"));
        Assert.Equal(["late", "morning"], both.Items.Select(i => i.DocumentNumber).ToArray());

        var fromOnly = await sut.ListAsync(Query("2026-11-28", null));
        Assert.Equal(["next", "late", "morning"], fromOnly.Items.Select(i => i.DocumentNumber).ToArray());

        var toOnly = await sut.ListAsync(Query(null, "2026-11-28"));
        Assert.Equal(["late", "morning", "early"], toOnly.Items.Select(i => i.DocumentNumber).ToArray());

        var inverted = await sut.ListAsync(Query("2026-11-29", "2026-11-27"));
        Assert.Empty(inverted.Items);
    }

    private static ProductProductionDocumentService CreateSut(TenantDbFixture fx, Guid userId)
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(t => t.TenantId).Returns(fx.TenantId);
        tenant.SetupGet(t => t.UserId).Returns(userId);
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<ProductProductionDocumentMappingProfile>())
            .CreateMapper();
        return new ProductProductionDocumentService(
            new Repository<ProductProductionDocument>(fx.Db),
            new Repository<ProductProductionLine>(fx.Db),
            new Repository<Product>(fx.Db),
            tenant.Object,
            new UnitOfWork(fx.Db),
            mapper,
            fx.Db);
    }

    private static ProductProductionDocument Doc(Guid tenantId, Guid userId, string number, DateTime occurredAtUtc) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DocumentNumber = number,
            CreatedByUserId = userId,
            OccurredAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc),
        };

    private static ListQuery Query(string? from, string? to)
    {
        var filters = new Dictionary<string, string>();
        if (from is not null)
            filters["from"] = from;
        if (to is not null)
            filters["to"] = to;
        return new ListQuery
        {
            Page = 1,
            PageSize = 25,
            SortBy = "occurredAtUtc",
            SortDir = "desc",
            Filters = filters,
        };
    }
}
