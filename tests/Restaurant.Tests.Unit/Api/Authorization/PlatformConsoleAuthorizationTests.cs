using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Restaurant.Api.Authorization;
using Restaurant.Application.Common.Options;
using Restaurant.Application.Features.Auth;

namespace Restaurant.Tests.Unit.Api.Authorization;

public sealed class PlatformConsoleAuthorizationTests
{
    private static PlatformConsoleAuthorizationHandler Handler() =>
        new(Options.Create(new PlatformOptions { AdminEmails = ["ops@host.local"] }));

    private static async Task<bool> AuthorizeAsync(ClaimsPrincipal user)
    {
        var handler = Handler();
        var context = new AuthorizationHandlerContext([new PlatformConsoleRequirement()], user, null);
        await handler.HandleAsync(context);
        return context.HasSucceeded;
    }

    [Fact]
    public async Task Succeeds_for_allowlisted_console_session()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Email, "ops@host.local"),
            new Claim(AuthWorkspaces.ClaimType, AuthWorkspaces.Console),
        ],
        "test"));

        Assert.True(await AuthorizeAsync(user));
    }

    [Fact]
    public async Task Fails_for_allowlisted_restaurant_session()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Email, "ops@host.local"),
            new Claim(AuthWorkspaces.ClaimType, AuthWorkspaces.Restaurant),
            new Claim("tenant_id", Guid.NewGuid().ToString()),
        ],
        "test"));

        Assert.False(await AuthorizeAsync(user));
    }

    [Fact]
    public async Task Fails_when_email_is_not_on_the_platform_list()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Email, "owner@demo.local"),
            new Claim(AuthWorkspaces.ClaimType, AuthWorkspaces.Console),
        ],
        "test"));

        Assert.False(await AuthorizeAsync(user));
    }
}
