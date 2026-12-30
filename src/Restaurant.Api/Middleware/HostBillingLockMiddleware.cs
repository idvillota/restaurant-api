using System.Text.Json;
using Microsoft.Extensions.Options;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Options;
using Restaurant.Api.Authorization;

namespace Restaurant.Api.Middleware;

public sealed class HostBillingLockMiddleware(RequestDelegate next)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task InvokeAsync(
        HttpContext context,
        IHostBillingService billing,
        IOptions<PlatformOptions> platform)
    {
        if (!MustEnforce(context, platform.Value))
        {
            await next(context);
            return;
        }

        var access = await billing.GetAccessAsync(context.RequestAborted);
        if (!access.IsLocked)
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(
            JsonSerializer.Serialize(
                new
                {
                    code = "host_billing_locked",
                    message = access.Message
                        ?? "El acceso a HOST está en pausa por membresía pendiente.",
                },
                JsonOptions));
    }

    public static bool MustEnforce(HttpContext context, PlatformOptions platform)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return false;
        if (HttpMethods.IsOptions(context.Request.Method))
            return false;

        var path = context.Request.Path.Value ?? string.Empty;
        if (IsExemptPath(path))
            return false;

        var email = PlatformAdminAuthorizationHandlerEmail.Resolve(context.User);
        var allowed = platform.AdminEmails ?? [];
        if (!string.IsNullOrWhiteSpace(email)
            && allowed.Any(a => string.Equals(a.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return true;
    }

    private static bool IsExemptPath(string path) =>
        path.StartsWith("/health", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/public/", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/platform/", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/host-billing", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/media", StringComparison.OrdinalIgnoreCase);
}
