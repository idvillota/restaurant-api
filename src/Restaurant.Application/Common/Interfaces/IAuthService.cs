using Restaurant.Application.Features.Auth;

namespace Restaurant.Application.Common.Interfaces;

public interface IAuthService
{
    Task<AuthResponseDto> RegisterTenantAsync(RegisterTenantDto dto, CancellationToken cancellationToken = default);
    Task<AuthResponseDto> LoginAsync(LoginDto dto, CancellationToken cancellationToken = default);

    /// <summary>Platform admin only: list active tenant memberships for the current user.</summary>
    Task<IReadOnlyList<LoginTenantOptionDto>> ListMyTenantsAsync(CancellationToken cancellationToken = default);

    /// <summary>Platform admin only: issue a new token for another membership (no password).</summary>
    Task<AuthResponseDto> SwitchTenantAsync(SwitchTenantDto dto, CancellationToken cancellationToken = default);

    /// <summary>Platform admin only: issue a console session with no restaurant tenant.</summary>
    Task<AuthResponseDto> EnterConsoleAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Always completes without revealing whether the email exists. Sends a one-time reset link when it does.
    /// </summary>
    Task<ForgotPasswordResultDto> RequestPasswordResetAsync(
        ForgotPasswordDto dto,
        CancellationToken cancellationToken = default);

    /// <summary>Consumes a valid reset token and sets a new password hash.</summary>
    Task ResetPasswordAsync(ResetPasswordDto dto, CancellationToken cancellationToken = default);
}
