using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Restaurant.Application.Common.Options;
using Restaurant.Application.Features.Auth;

namespace Restaurant.Api.Authorization;

public static class PlatformAuthorizationPolicies
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string PlatformConsole = "PlatformConsole";
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequirePlatformAdminAttribute : AuthorizeAttribute
{
    public RequirePlatformAdminAttribute()
    {
        Policy = PlatformAuthorizationPolicies.PlatformAdmin;
    }
}

public sealed class PlatformAdminAuthorizationHandler : AuthorizationHandler<PlatformAdminRequirement>
{
    private readonly PlatformOptions _options;

    public PlatformAdminAuthorizationHandler(IOptions<PlatformOptions> options)
    {
        _options = options.Value;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PlatformAdminRequirement requirement)
    {
        var email = PlatformAdminAuthorizationHandlerEmail.Resolve(context.User);
        if (string.IsNullOrWhiteSpace(email))
            return Task.CompletedTask;

        var allowed = _options.AdminEmails ?? [];
        var emailAllowed = allowed.Any(a =>
            string.Equals(a.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!emailAllowed)
            return Task.CompletedTask;

        context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public sealed class PlatformConsoleAuthorizationHandler : AuthorizationHandler<PlatformConsoleRequirement>
{
    private readonly PlatformOptions _options;

    public PlatformConsoleAuthorizationHandler(IOptions<PlatformOptions> options)
    {
        _options = options.Value;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PlatformConsoleRequirement requirement)
    {
        var email = PlatformAdminAuthorizationHandlerEmail.Resolve(context.User);
        if (string.IsNullOrWhiteSpace(email))
            return Task.CompletedTask;

        var allowed = _options.AdminEmails ?? [];
        var emailAllowed = allowed.Any(a =>
            string.Equals(a.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!emailAllowed)
            return Task.CompletedTask;

        var workspace = context.User.FindFirstValue(AuthWorkspaces.ClaimType);
        if (!string.Equals(workspace, AuthWorkspaces.Console, StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;

        context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public static class PlatformAdminAuthorizationHandlerEmail
{
    public static string? Resolve(ClaimsPrincipal user) =>
        user.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? user.FindFirstValue(ClaimTypes.Email)
        ?? user.FindFirstValue("email");
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequirePlatformConsoleAttribute : AuthorizeAttribute
{
    public RequirePlatformConsoleAttribute()
    {
        Policy = PlatformAuthorizationPolicies.PlatformConsole;
    }
}

public sealed class PlatformAdminRequirement : IAuthorizationRequirement;

public sealed class PlatformConsoleRequirement : IAuthorizationRequirement;
