using Microsoft.EntityFrameworkCore;
using Moq;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Domain.Entities;
using Restaurant.Infrastructure.Services;
using Restaurant.Tests.Unit.Support;

namespace Restaurant.Tests.Unit.Infrastructure.Services;

public sealed class TenantSettingsServiceOperatingReadTests
{
    [Fact]
    public async Task GetOperatingAsync_returns_counter_flag_without_sensitive_fields_or_dian_write()
    {
        using var fx = new TenantDbFixture();
        await fx.Db.TenantSettings.AddAsync(new TenantSettings
        {
            TenantId = fx.TenantId,
            TradeName = "Raiz",
            TaxId = "900123",
            DianResolutionNumber = "1876",
            DianResolutionFrom = 10,
            DianNextConsecutive = 10,
            BreBKey = "secret-key",
            CounterServiceEnabled = true,
            CounterUsesPager = true,
        });
        await fx.Db.Bills.AddAsync(new Bill
        {
            Id = Guid.NewGuid(),
            TenantId = fx.TenantId,
            CustomerId = Guid.NewGuid(),
            Number = "BILL-DIAN",
            DianConsecutiveNumber = 25,
        });
        await fx.Db.SaveChangesAsync();

        var media = new Mock<IProductImageStorage>();
        media.Setup(m => m.GetPublicUrl(It.IsAny<string?>())).Returns((string? path) => path);
        var products = new Mock<IProductService>();
        var service = new TenantSettingsService(fx.Db, fx.TenantContext, media.Object, products.Object);

        var operating = await service.GetOperatingAsync();

        Assert.True(operating.CounterServiceEnabled);
        Assert.True(operating.CounterUsesPager);
        Assert.Equal("Raiz", operating.TradeName);
        Assert.Equal(string.Empty, operating.TaxId);
        Assert.Null(operating.DianResolutionNumber);
        Assert.Null(operating.BreBKey);

        var stored = await fx.Db.TenantSettings.AsNoTracking().SingleAsync();
        Assert.Equal(10, stored.DianNextConsecutive);
    }

    [Fact]
    public async Task GetAsync_still_returns_full_settings_for_administrators()
    {
        using var fx = new TenantDbFixture();
        await fx.Db.TenantSettings.AddAsync(new TenantSettings
        {
            TenantId = fx.TenantId,
            TradeName = "Raiz",
            TaxId = "900123",
            DianResolutionNumber = "1876",
            BreBKey = "secret-key",
            CounterServiceEnabled = true,
        });
        await fx.Db.SaveChangesAsync();

        var media = new Mock<IProductImageStorage>();
        media.Setup(m => m.GetPublicUrl(It.IsAny<string?>())).Returns((string? path) => path);
        var products = new Mock<IProductService>();
        var service = new TenantSettingsService(fx.Db, fx.TenantContext, media.Object, products.Object);

        var full = await service.GetAsync();

        Assert.Equal("900123", full.TaxId);
        Assert.Equal("1876", full.DianResolutionNumber);
        Assert.Equal("secret-key", full.BreBKey);
        Assert.True(full.CounterServiceEnabled);
    }
}
