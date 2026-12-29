using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using Restaurant.Application.Features.Auth;
using Restaurant.Infrastructure.Identity;

namespace Restaurant.Tests.Unit.Infrastructure.Identity;

public sealed class JwtTokenServiceTests
{
    private static JwtTokenService CreateSut() =>
        new(Options.Create(new JwtSettings
        {
            Issuer = "RestaurantManagement",
            Audience = "RestaurantClients",
            SigningKey = "unit-test-signing-key-minimum-32-chars!!",
            AccessTokenMinutes = 60,
        }));

    [Fact]
    public void Restaurant_token_includes_tenant_and_restaurant_workspace()
    {
        var tenantId = Guid.NewGuid();
        var token = CreateSut().CreateAccessToken(
            Guid.NewGuid(),
            tenantId,
            "chef@example.com",
            ["Administrator"],
            ["dashboard.view"]);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal(tenantId.ToString(), jwt.Claims.Single(c => c.Type == "tenant_id").Value);
        Assert.Equal(AuthWorkspaces.Restaurant, jwt.Claims.Single(c => c.Type == AuthWorkspaces.ClaimType).Value);
    }

    [Fact]
    public void Console_token_has_no_tenant_claim()
    {
        var token = CreateSut().CreateConsoleAccessToken(Guid.NewGuid(), "ops@host.local");
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.DoesNotContain(jwt.Claims, c => c.Type == "tenant_id");
        Assert.Equal(AuthWorkspaces.Console, jwt.Claims.Single(c => c.Type == AuthWorkspaces.ClaimType).Value);
        Assert.Equal("ops@host.local", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Email).Value);
    }
}
