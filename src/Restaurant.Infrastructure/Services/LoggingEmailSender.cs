using Microsoft.Extensions.Logging;
using Restaurant.Application.Common.Interfaces;

namespace Restaurant.Infrastructure.Services;

/// <summary>Dev/local sender: writes the email to logs (includes reset links). Do not use in production.</summary>
public sealed class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendAsync(
        string toEmail,
        string subject,
        string plainTextBody,
        string? htmlBody = null,
        IReadOnlyList<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Email (Logging provider) To={To} Subject={Subject} Attachments={Count}\n{Body}",
            toEmail,
            subject,
            attachments?.Count ?? 0,
            plainTextBody);
        return Task.CompletedTask;
    }
}
