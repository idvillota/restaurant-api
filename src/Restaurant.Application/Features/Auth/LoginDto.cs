namespace Restaurant.Application.Features.Auth;

public sealed class LoginDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? TenantSlug { get; set; }

    /// <summary>Set to console to enter Consola Hinova. Restaurant login omits this.</summary>
    public string? Workspace { get; set; }
}
