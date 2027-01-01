using Restaurant.Application.Features.Sales.Bills;

namespace Restaurant.Tests.Unit.Application.Sales;

public sealed class TenantSettingsOperatingReadTests
{
    [Fact]
    public void ToOperatingRead_keeps_operating_flags_and_omits_sensitive_fields()
    {
        var full = new TenantSettingsDto
        {
            TenantId = Guid.NewGuid(),
            TradeName = "Raiz",
            LegalName = "Raiz SAS",
            LogoUrl = "/logo.png",
            TaxId = "900123",
            TaxRegime = "Común",
            LegalRepresentative = "Ana",
            AddressLine = "Calle 1",
            City = "Bogotá",
            Country = "Colombia",
            Phone = "300123",
            PrinterMac = "AA:BB",
            DianResolutionNumber = "1876",
            DianResolutionFrom = 1,
            DianResolutionTo = 1000,
            DianNextConsecutive = 42,
            InvoiceNumberPrefix = "FE",
            BreBKey = "secret-key",
            BreBKeyType = 1,
            MaxDiscountPercent = 15,
            ImpoconsumoPercent = 8,
            CounterServiceEnabled = true,
            CounterUsesPager = true,
            TiqueterasEnabled = true,
            RappiPaymentsEnabled = true,
            BarcodesEnabled = false,
            StockControlMode = 0,
            InventoryEnabled = true,
            KitchenTicketPrintMode = 2,
            ThermalPaperWidthMm = 80,
            KitchenTicketFontSize = 1,
        };

        var operating = full.ToOperatingRead();

        Assert.Equal(full.TenantId, operating.TenantId);
        Assert.Equal("Raiz", operating.TradeName);
        Assert.Equal("Raiz SAS", operating.LegalName);
        Assert.Equal("/logo.png", operating.LogoUrl);
        Assert.True(operating.CounterServiceEnabled);
        Assert.True(operating.CounterUsesPager);
        Assert.True(operating.TiqueterasEnabled);
        Assert.True(operating.RappiPaymentsEnabled);
        Assert.False(operating.BarcodesEnabled);
        Assert.Equal(2, operating.KitchenTicketPrintMode);
        Assert.Equal(80, operating.ThermalPaperWidthMm);
        Assert.Equal(1, operating.KitchenTicketFontSize);

        Assert.Equal(string.Empty, operating.TaxId);
        Assert.Equal(string.Empty, operating.TaxRegime);
        Assert.Null(operating.LegalRepresentative);
        Assert.Equal(string.Empty, operating.AddressLine);
        Assert.Null(operating.Phone);
        Assert.Null(operating.PrinterMac);
        Assert.Null(operating.DianResolutionNumber);
        Assert.Equal(0, operating.DianNextConsecutive);
        Assert.Null(operating.InvoiceNumberPrefix);
        Assert.Null(operating.BreBKey);
        Assert.Null(operating.BreBKeyType);
        Assert.Equal(0, operating.MaxDiscountPercent);
    }
}
