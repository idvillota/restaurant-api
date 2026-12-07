using Restaurant.Domain.Common;

namespace Restaurant.Domain.Entities;

/// <summary>One-time token for email-based password recovery (global user, not tenant-scoped).</summary>
public class PasswordResetToken : EntityBase
{
    public Guid UserId { get; set; }
    /// <summary>SHA-256 hex of the raw token sent in the email link.</summary>
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }

    public User User { get; set; } = null!;
}
