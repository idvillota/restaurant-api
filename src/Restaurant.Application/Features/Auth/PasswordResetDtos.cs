using System.ComponentModel.DataAnnotations;

namespace Restaurant.Application.Features.Auth;

public sealed class ForgotPasswordDto
{
    [Required]
    [EmailAddress]
    [MaxLength(320)]
    public string Email { get; set; } = string.Empty;
}

public sealed class ForgotPasswordResultDto
{
    public string Message { get; set; } =
        "Si el correo está registrado, enviamos un enlace para restablecer la contraseña.";

    /// <summary>
    /// Present only when Email:Provider is Logging (no real SMTP). Useful for local testing.
    /// </summary>
    public string? DevResetUrl { get; set; }
}

public sealed class ResetPasswordDto
{
    [Required]
    [MinLength(20)]
    [MaxLength(200)]
    public string Token { get; set; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(200)]
    public string NewPassword { get; set; } = string.Empty;
}
