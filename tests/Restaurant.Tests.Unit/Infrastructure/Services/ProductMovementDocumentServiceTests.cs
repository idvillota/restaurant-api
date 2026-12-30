using AutoMapper;
using Restaurant.Application.Features.Inventory.ProductMovements;
using Restaurant.Application.Mapping;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Persistence;
using Restaurant.Infrastructure.Services;
using Restaurant.Tests.Unit.Support;

namespace Restaurant.Tests.Unit.Infrastructure.Services;

public sealed class ProductMovementDocumentServiceTests
{
    private static ProductMovementDocumentService CreateSut(TenantDbFixture fx)
    {
        var mapper = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<ProductMovementDocumentMappingProfile>();
            cfg.AddProfile<ProductMovementTypeMappingProfile>();
        }).CreateMapper();

        return new ProductMovementDocumentService(
            fx.Repository<ProductMovementDocument>(),
            fx.Repository<ProductMovement>(),
            fx.Repository<Product>(),
            fx.Repository<ProductMovementType>(),
            fx.TenantContext,
            fx.UnitOfWork,
            mapper,
            fx.Db);
    }

    private static async Task<(Guid TypeId, Guid ProductId)> SeedProductUnitsTenantAsync(
        TenantDbFixture fx,
        Guid userId)
    {
        fx.TenantContext.UserId = userId;
        var typeId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var productTypeId = Guid.NewGuid();

        fx.Db.TenantSettings.Add(new TenantSettings
        {
            TenantId = fx.TenantId,
            StockControlMode = StockControlMode.ProductUnits,
            MaxDiscountPercent = 10m,
            OperationalDayCutoffHour = 4,
        });
        fx.Db.Users.Add(new User
        {
            Id = userId,
            Email = "admin@test.local",
            NormalizedEmail = "ADMIN@TEST.LOCAL",
            PasswordHash = "hash",
        });
        fx.Db.ProductTypes.Add(new ProductType
        {
            Id = productTypeId,
            TenantId = fx.TenantId,
            Name = "Bebidas",
            IsActive = true,
        });
        fx.Db.Products.Add(new Product
        {
            Id = productId,
            TenantId = fx.TenantId,
            ProductTypeId = productTypeId,
            Name = "Agua",
            CompositionType = EProductType.Resale,
            UnitPrice = 2000m,
            StockQuantity = 10m,
            IsActive = true,
        });
        fx.Db.ProductMovementTypes.Add(new ProductMovementType
        {
            Id = typeId,
            TenantId = fx.TenantId,
            Name = "Consumo interno",
            IsInput = false,
            IsActive = true,
        });
        await fx.Db.SaveChangesAsync();
        return (typeId, productId);
    }

    [Fact]
    public async Task CreateAsync_salida_reduces_stock_when_product_units()
    {
        using var fx = new TenantDbFixture();
        var userId = Guid.NewGuid();
        var (typeId, productId) = await SeedProductUnitsTenantAsync(fx, userId);
        var sut = CreateSut(fx);

        var doc = await sut.CreateAsync(new CreateProductMovementDocumentDto
        {
            ProductMovementTypeId = typeId,
            DocumentNumber = "MOV-1",
            Notes = "Prueba",
            Lines = [new CreateProductMovementLineDto { ProductId = productId, Quantity = 3m }],
        });

        Assert.Equal("MOV-1", doc.DocumentNumber);
        Assert.False(doc.IsInput);
        Assert.Equal(1, doc.LineCount);

        var product = await fx.Db.Products.FindAsync(productId);
        Assert.Equal(7m, product!.StockQuantity);
    }

    [Fact]
    public async Task CreateAsync_rejects_when_inventory_off()
    {
        using var fx = new TenantDbFixture();
        var userId = Guid.NewGuid();
        fx.TenantContext.UserId = userId;
        var typeId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var productTypeId = Guid.NewGuid();

        fx.Db.TenantSettings.Add(new TenantSettings
        {
            TenantId = fx.TenantId,
            StockControlMode = StockControlMode.None,
            InventoryEnabled = false,
            MaxDiscountPercent = 10m,
            OperationalDayCutoffHour = 4,
        });
        fx.Db.Users.Add(new User
        {
            Id = userId,
            Email = "admin@test.local",
            NormalizedEmail = "ADMIN@TEST.LOCAL",
            PasswordHash = "hash",
        });
        fx.Db.ProductTypes.Add(new ProductType
        {
            Id = productTypeId,
            TenantId = fx.TenantId,
            Name = "Bebidas",
            IsActive = true,
        });
        fx.Db.Products.Add(new Product
        {
            Id = productId,
            TenantId = fx.TenantId,
            ProductTypeId = productTypeId,
            Name = "Agua",
            CompositionType = EProductType.Resale,
            UnitPrice = 2000m,
            StockQuantity = 10m,
            IsActive = true,
        });
        fx.Db.ProductMovementTypes.Add(new ProductMovementType
        {
            Id = typeId,
            TenantId = fx.TenantId,
            Name = "Consumo interno",
            IsInput = false,
            IsActive = true,
        });
        await fx.Db.SaveChangesAsync();

        var sut = CreateSut(fx);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.CreateAsync(new CreateProductMovementDocumentDto
            {
                ProductMovementTypeId = typeId,
                DocumentNumber = "MOV-1",
                Lines = [new CreateProductMovementLineDto { ProductId = productId, Quantity = 1m }],
            }));

        Assert.Contains("inventario", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
