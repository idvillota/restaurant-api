using Restaurant.Application.Features.HostBilling;

namespace Restaurant.Tests.Unit.Application.HostBilling;

public sealed class HostPaymentReferenceTests
{
    [Fact]
    public void Uses_slug_without_hyphen_and_month_year()
    {
        var reference = HostPaymentReference.Build("nuestro-cafe", 2026, 11);

        Assert.Equal("nuestrocafe1126", reference);
        Assert.True(reference.Length <= HostPaymentReference.MaxLength);
    }

    [Fact]
    public void Truncates_long_slug_to_14_and_keeps_period()
    {
        var reference = HostPaymentReference.Build("restaurante-del-centro", 2026, 11);

        Assert.Equal("restaurantedel1126", reference);
        Assert.Equal(18, reference.Length);
        Assert.EndsWith("1126", reference);
    }

    [Fact]
    public void Disambiguator_shortens_the_alias_so_period_still_fits()
    {
        var reference = HostPaymentReference.Build("restaurante-del-centro", 2026, 11, "ab");

        Assert.Equal("restaurantedab1126", reference);
        Assert.Equal(18, reference.Length);
        Assert.EndsWith("1126", reference);
    }

    [Fact]
    public void Empty_slug_uses_host()
    {
        Assert.Equal("host1226", HostPaymentReference.Build("---", 2026, 12));
    }

    [Theory]
    [InlineData("H2612ebfa069bb5", true)]
    [InlineData("nuestrocafe1226", false)]
    [InlineData("H2612", false)]
    public void Detects_legacy_references(string reference, bool expected)
    {
        Assert.Equal(expected, HostPaymentReference.IsLegacy(reference));
    }
}
