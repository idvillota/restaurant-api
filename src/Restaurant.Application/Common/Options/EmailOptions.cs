namespace Restaurant.Application.Common.Options;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Logging | Smtp. Logging writes the message (incl. reset link) to logs — local fallback only.</summary>
    public string Provider { get; set; } = "Logging";

    /// <summary>Public SPA origin used to build password-reset links (no trailing slash).</summary>
    public string PublicAppBaseUrl { get; set; } = "http://localhost:5173";

    public string FromAddress { get; set; } = "noreply@localhost";

    public string FromDisplayName { get; set; } = "Host";

    public int ResetTokenMinutes { get; set; } = 60;

    public SmtpEmailOptions Smtp { get; set; } = new();
}

public sealed class SmtpEmailOptions
{
    /// <summary>e.g. smtp.mi.com.co</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>587 (STARTTLS) or 465 (SSL).</summary>
    public int Port { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
