using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Options;

namespace Restaurant.Infrastructure.Services;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(
        string toEmail,
        string subject,
        string plainTextBody,
        string? htmlBody = null,
        IReadOnlyList<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default)
    {
        var smtp = _options.Smtp;
        if (string.IsNullOrWhiteSpace(smtp.Host))
            throw new InvalidOperationException("Email:Smtp:Host is required.");
        if (string.IsNullOrWhiteSpace(smtp.Username) || string.IsNullOrWhiteSpace(smtp.Password))
            throw new InvalidOperationException("Email:Smtp:Username and Password are required.");

        var fromAddress = string.IsNullOrWhiteSpace(_options.FromAddress)
            ? smtp.Username.Trim()
            : _options.FromAddress.Trim();
        var displayName = string.IsNullOrWhiteSpace(_options.FromDisplayName)
            ? "Host"
            : _options.FromDisplayName.Trim();

        using var message = new MailMessage
        {
            From = new MailAddress(fromAddress, displayName),
            Subject = subject,
        };
        message.To.Add(toEmail.Trim());

        if (!string.IsNullOrWhiteSpace(htmlBody))
        {
            message.AlternateViews.Add(
                AlternateView.CreateAlternateViewFromString(plainTextBody, null, "text/plain"));
            message.AlternateViews.Add(
                AlternateView.CreateAlternateViewFromString(htmlBody, null, "text/html"));
        }
        else
        {
            message.Body = plainTextBody;
            message.IsBodyHtml = false;
        }

        var attachmentStreams = new List<MemoryStream>();
        if (attachments is not null)
        {
            foreach (var file in attachments)
            {
                var stream = new MemoryStream(file.Content);
                attachmentStreams.Add(stream);
                message.Attachments.Add(new Attachment(stream, file.FileName, file.ContentType));
            }
        }

        using var client = new SmtpClient(smtp.Host.Trim(), smtp.Port <= 0 ? 587 : smtp.Port)
        {
            EnableSsl = smtp.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(smtp.Username.Trim(), smtp.Password),
        };

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation(
                "Sent SMTP email From={From} To={To} Subject={Subject} via {Host}:{Port}",
                fromAddress,
                toEmail,
                subject,
                smtp.Host,
                client.Port);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send SMTP email From={From} To={To} Subject={Subject}",
                fromAddress,
                toEmail,
                subject);
            throw;
        }
        finally
        {
            foreach (var stream in attachmentStreams)
                stream.Dispose();
        }
    }
}
