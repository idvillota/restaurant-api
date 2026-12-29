namespace Restaurant.Application.Common.Interfaces;

public interface IJwtTokenService
{
    string CreateAccessToken(
        Guid userId,
        Guid tenantId,
        string email,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions);

    /// <summary>Platform console session: authenticated allowlisted user, no restaurant tenant.</summary>
    string CreateConsoleAccessToken(Guid userId, string email);
}
