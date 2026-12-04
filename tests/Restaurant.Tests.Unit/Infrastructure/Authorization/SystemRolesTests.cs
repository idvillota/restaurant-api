using Restaurant.Infrastructure.Authorization;

namespace Restaurant.Tests.Unit.Infrastructure.Authorization;

public sealed class SystemRolesTests
{
    [Theory]
    [InlineData(SystemRoles.Administrator)]
    [InlineData(SystemRoles.Owner)]
    [InlineData(SystemRoles.Manager)]
    public void CanAccessPaidBillArchive_allows_admin_roles(string role)
    {
        Assert.True(SystemRoles.CanAccessPaidBillArchive([role]));
        Assert.True(SystemRoles.CanChargeOnOpenShift([role]));
    }

    [Theory]
    [InlineData(SystemRoles.Cashier)]
    [InlineData(SystemRoles.Waitress)]
    [InlineData(SystemRoles.Staff)]
    public void CanAccessPaidBillArchive_denies_non_admin_roles(string role)
    {
        Assert.False(SystemRoles.CanAccessPaidBillArchive([role]));
        Assert.False(SystemRoles.CanChargeOnOpenShift([role]));
    }

    [Fact]
    public void CanAccessPaidBillArchive_denies_null_or_empty()
    {
        Assert.False(SystemRoles.CanAccessPaidBillArchive(null));
        Assert.False(SystemRoles.CanAccessPaidBillArchive([]));
    }
}
