using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Restaurant.Application.Authorization;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Options;
using Restaurant.Application.Features.HostBilling;
using Restaurant.Application.Features.Sales.Bills;
using Restaurant.Domain.Entities;
using Restaurant.Domain.Enums;
using Restaurant.Infrastructure.Authorization;
using Restaurant.Infrastructure.HostBilling;
using Restaurant.Infrastructure.Persistence;

namespace Restaurant.Infrastructure.Services;

public sealed class HostBillingService : IHostBillingService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IHostBillingClock _clock;
    private readonly IEmailSender _email;
    private readonly PlatformOptions _platform;
    private readonly EmailOptions _emailOptions;
    private readonly ILogger<HostBillingService> _logger;

    public HostBillingService(
        ApplicationDbContext db,
        ICurrentTenantContext tenantContext,
        IHostBillingClock clock,
        IEmailSender email,
        IOptions<PlatformOptions> platform,
        IOptions<EmailOptions> emailOptions,
        ILogger<HostBillingService> logger)
    {
        _db = db;
        _tenantContext = tenantContext;
        _clock = clock;
        _email = email;
        _platform = platform.Value;
        _emailOptions = emailOptions.Value;
        _logger = logger;
    }

    public async Task<HostBillingAccessDto> GetAccessAsync(CancellationToken cancellationToken = default)
    {
        if (_tenantContext.TenantId is not { } tenantId || tenantId == Guid.Empty)
        {
            return new HostBillingAccessDto { IsLocked = false, CanOpenPaymentPage = false };
        }

        var today = await LocalTodayAsync(tenantId, cancellationToken);
        var invoices = await OverdueCandidatesAsync(tenantId, cancellationToken);
        var locked = invoices.Any(i =>
            HostBillingCalendar.InvoiceLocksAccess(i.Status, i.PeriodYear, i.PeriodMonth, today));
        var current = invoices.FirstOrDefault(i => i.PeriodYear == today.Year && i.PeriodMonth == today.Month);
        var reminder = current is not null
            && current.Status == HostSubscriptionInvoiceStatus.Pending
            && HostBillingCalendar.ShowInAppReminder(today);

        return new HostBillingAccessDto
        {
            IsLocked = locked,
            ShowInAppReminder = reminder,
            CanOpenPaymentPage = true,
            Message = locked
                ? "El acceso a HOST está en pausa por membresía pendiente. Informe el pago o espere la revisión."
                : reminder
                    ? "La membresía HOST de este mes sigue pendiente. Informe el pago antes del día 11 para no pausar el acceso."
                    : null,
            PeriodYear = current?.PeriodYear,
            PeriodMonth = current?.PeriodMonth,
            Status = current is null ? null : current.Status.ToString(),
        };
    }

    public async Task<HostBillingInvoiceDto?> GetCurrentInvoiceAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var today = await LocalTodayAsync(tenantId, cancellationToken);
        var invoice = await EnsureCurrentInvoiceAsync(tenantId, today, cancellationToken);
        if (invoice is null)
            return null;
        var pay = await ResolvePaySourceAsync(cancellationToken);
        return MapInvoice(invoice, today, pay);
    }

    public async Task SubmitForReviewAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var userId = _tenantContext.UserId;
        var today = await LocalTodayAsync(tenantId, cancellationToken);
        var invoice = await EnsureCurrentInvoiceAsync(tenantId, today, cancellationToken)
            ?? throw new InvalidOperationException("Este local no tiene una membresía HOST configurada.");

        if (invoice.Status == HostSubscriptionInvoiceStatus.Paid)
            throw new InvalidOperationException("Esta cuota ya está pagada.");

        invoice.Status = HostSubscriptionInvoiceStatus.InReview;
        invoice.SubmittedForReviewAtUtc = _clock.UtcNow;
        invoice.SubmittedByUserId = userId;
        await _db.SaveChangesAsync(cancellationToken);
        await TrySendReviewNoticeToHinovaAsync(tenantId, invoice, cancellationToken);
    }

    public async Task RunMaintenanceAsync(CancellationToken cancellationToken = default)
    {
        await RewriteLegacyReferencesAsync(cancellationToken);

        var tenants = await _db.Tenants.IgnoreQueryFilters()
            .Where(t => t.IsActive && t.MonthlyHostFee > 0)
            .Select(t => new { t.Id, t.TimeZoneId, t.MonthlyHostFee, t.Name })
            .ToListAsync(cancellationToken);

        foreach (var tenant in tenants)
        {
            var zone = _clock.ResolveZone(tenant.TimeZoneId);
            var today = HostBillingCalendar.ToLocalDate(_clock.UtcNow, zone);
            var invoice = await EnsureCurrentInvoiceAsync(tenant.Id, today, cancellationToken);
            if (invoice is null)
                continue;
            await TrySendEmailsAsync(tenant.Id, tenant.Name, invoice, today, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<PlatformHostBillingRowDto>> ListPlatformAsync(
        CancellationToken cancellationToken = default)
    {
        var tenants = await _db.Tenants.IgnoreQueryFilters()
            .OrderBy(t => t.Name)
            .Select(t => new { t.Id, t.Name, t.Slug, t.MonthlyHostFee, t.IsActive, t.TimeZoneId })
            .ToListAsync(cancellationToken);

        var tenantIds = tenants.Select(t => t.Id).ToList();
        await RewriteLegacyReferencesAsync(cancellationToken);

        var invoices = await _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .Where(i => tenantIds.Contains(i.TenantId))
            .ToListAsync(cancellationToken);

        var rows = new List<PlatformHostBillingRowDto>(tenants.Count);
        foreach (var tenant in tenants)
        {
            var zone = _clock.ResolveZone(tenant.TimeZoneId);
            var today = HostBillingCalendar.ToLocalDate(_clock.UtcNow, zone);
            var current = invoices.FirstOrDefault(i =>
                i.TenantId == tenant.Id && i.PeriodYear == today.Year && i.PeriodMonth == today.Month);
            var locked = invoices.Any(i =>
                i.TenantId == tenant.Id
                && HostBillingCalendar.InvoiceLocksAccess(i.Status, i.PeriodYear, i.PeriodMonth, today));
            rows.Add(new PlatformHostBillingRowDto
            {
                TenantId = tenant.Id,
                TenantName = tenant.Name,
                TenantSlug = tenant.Slug,
                MonthlyHostFee = tenant.MonthlyHostFee,
                IsActive = tenant.IsActive,
                CurrentInvoice = current is null ? null : MapInvoice(current, today, forPayer: false),
                IsLocked = locked,
            });
        }

        return rows;
    }

    public async Task SetTenantFeeAsync(
        Guid tenantId,
        decimal monthlyHostFee,
        CancellationToken cancellationToken = default)
    {
        if (monthlyHostFee < 0)
            throw new InvalidOperationException("La membresía HOST no puede ser negativa.");

        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Local no encontrado.");

        tenant.MonthlyHostFee = decimal.Round(monthlyHostFee, 2, MidpointRounding.AwayFromZero);
        await _db.SaveChangesAsync(cancellationToken);

        if (tenant.MonthlyHostFee > 0 && tenant.IsActive)
        {
            var today = HostBillingCalendar.ToLocalDate(_clock.UtcNow, _clock.ResolveZone(tenant.TimeZoneId));
            await EnsureCurrentInvoiceAsync(tenant.Id, today, cancellationToken);
        }
    }

    public async Task MarkPaidAsync(Guid invoiceId, string? note, CancellationToken cancellationToken = default)
    {
        var invoice = await _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
            ?? throw new InvalidOperationException("Cuenta de cobro HOST no encontrada.");

        invoice.Status = HostSubscriptionInvoiceStatus.Paid;
        invoice.PaidAtUtc = _clock.UtcNow;
        invoice.ReviewedByUserId = _tenantContext.UserId;
        invoice.ReviewNote = TrimNote(note);
        await _db.SaveChangesAsync(cancellationToken);
        await TrySendPaidInvoiceEmailAsync(invoice, cancellationToken);
    }

    public async Task RejectReviewAsync(Guid invoiceId, string? note, CancellationToken cancellationToken = default)
    {
        var invoice = await _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
            ?? throw new InvalidOperationException("Cuenta de cobro HOST no encontrada.");

        invoice.Status = HostSubscriptionInvoiceStatus.Pending;
        invoice.SubmittedForReviewAtUtc = null;
        invoice.SubmittedByUserId = null;
        invoice.ReviewedByUserId = _tenantContext.UserId;
        invoice.ReviewNote = TrimNote(note);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private Guid RequireTenant()
    {
        if (_tenantContext.TenantId is not { } tenantId || tenantId == Guid.Empty)
            throw new InvalidOperationException("Tenant context is not available.");
        return tenantId;
    }

    private async Task<DateOnly> LocalTodayAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var zoneId = await _db.Tenants.IgnoreQueryFilters()
            .Where(t => t.Id == tenantId)
            .Select(t => t.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);
        return HostBillingCalendar.ToLocalDate(_clock.UtcNow, _clock.ResolveZone(zoneId));
    }

    private async Task<List<HostSubscriptionInvoice>> OverdueCandidatesAsync(
        Guid tenantId,
        CancellationToken cancellationToken) =>
        await _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .Where(i => i.TenantId == tenantId)
            .ToListAsync(cancellationToken);

    private async Task<HostSubscriptionInvoice?> EnsureCurrentInvoiceAsync(
        Guid tenantId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.MonthlyHostFee, t.Slug })
            .FirstOrDefaultAsync(cancellationToken);
        if (tenant is null || tenant.MonthlyHostFee <= 0)
            return null;

        var existing = await _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                i => i.TenantId == tenantId && i.PeriodYear == today.Year && i.PeriodMonth == today.Month,
                cancellationToken);
        if (existing is not null)
        {
            await RewriteLegacyReferenceAsync(existing, tenant.Slug, cancellationToken);
            return existing;
        }

        var invoice = new HostSubscriptionInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PeriodYear = today.Year,
            PeriodMonth = today.Month,
            Amount = decimal.Round(tenant.MonthlyHostFee, 2, MidpointRounding.AwayFromZero),
            Status = HostSubscriptionInvoiceStatus.Pending,
        };
        invoice.PaymentReference = await NextPaymentReferenceAsync(
            tenant.Slug,
            today.Year,
            today.Month,
            invoice.Id,
            cancellationToken);
        var pay = await ResolvePaySourceAsync(cancellationToken);
        invoice.QrPayload = TryBuildQr(pay, invoice.Amount, invoice.PaymentReference);

        await _db.HostSubscriptionInvoices.AddAsync(invoice, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return invoice;
    }

    private async Task RewriteLegacyReferencesAsync(CancellationToken cancellationToken)
    {
        var invoices = await _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .ToListAsync(cancellationToken);
        var tenantIds = invoices.Select(i => i.TenantId).Distinct().ToList();
        var slugs = await _db.Tenants.IgnoreQueryFilters()
            .Where(t => tenantIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Slug, cancellationToken);

        foreach (var invoice in invoices)
        {
            if (!slugs.TryGetValue(invoice.TenantId, out var slug))
                continue;
            await RewriteLegacyReferenceAsync(invoice, slug, cancellationToken);
        }
    }

    private async Task RewriteLegacyReferenceAsync(
        HostSubscriptionInvoice invoice,
        string slug,
        CancellationToken cancellationToken)
    {
        if (!HostPaymentReference.IsLegacy(invoice.PaymentReference))
            return;

        invoice.PaymentReference = await NextPaymentReferenceAsync(
            slug,
            invoice.PeriodYear,
            invoice.PeriodMonth,
            invoice.Id,
            cancellationToken);
        var pay = await ResolvePaySourceAsync(cancellationToken);
        invoice.QrPayload = TryBuildQr(pay, invoice.Amount, invoice.PaymentReference);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> NextPaymentReferenceAsync(
        string slug,
        int year,
        int month,
        Guid invoiceId,
        CancellationToken cancellationToken)
    {
        var reference = HostPaymentReference.Build(slug, year, month);
        if (!await PaymentReferenceTakenAsync(reference, invoiceId, cancellationToken))
            return reference;

        reference = HostPaymentReference.Build(slug, year, month, invoiceId.ToString("N"));
        if (!await PaymentReferenceTakenAsync(reference, invoiceId, cancellationToken))
            return reference;

        return HostPaymentReference.Build(invoiceId.ToString("N"), year, month);
    }

    private Task<bool> PaymentReferenceTakenAsync(
        string reference,
        Guid invoiceId,
        CancellationToken cancellationToken) =>
        _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .AnyAsync(i => i.PaymentReference == reference && i.Id != invoiceId, cancellationToken);

    public async Task<HostBillingPaySettingsDto> GetPaySettingsAsync(CancellationToken cancellationToken = default)
    {
        var pay = await ResolvePaySourceAsync(cancellationToken);
        return MapPaySettings(pay);
    }

    public async Task<HostBillingPaySettingsDto> UpdatePaySettingsAsync(
        UpdateHostBillingPaySettingsDto dto,
        CancellationToken cancellationToken = default)
    {
        var display = ParseDisplay(dto.PayDisplayMode);
        var key = string.IsNullOrWhiteSpace(dto.BreBKey) ? null : dto.BreBKey.Trim();
        BreBKeyType? keyType = null;
        if (key is not null)
        {
            if (dto.BreBKeyType is not { } raw || !Enum.IsDefined(typeof(BreBKeyType), raw))
                throw new InvalidOperationException("Seleccione el tipo de llave Bre-B.");
            keyType = (BreBKeyType)raw;
        }

        var merchant = (dto.MerchantName ?? "Hinova").Trim();
        var city = (dto.City ?? "Bogotá").Trim();
        if (merchant.Length == 0 || city.Length == 0)
            throw new InvalidOperationException("Nombre comercial y ciudad son obligatorios.");

        var row = await _db.PlatformHostBillingSettings.IgnoreQueryFilters()
            .OrderBy(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            row = new PlatformHostBillingSettings { Id = Guid.NewGuid() };
            await _db.PlatformHostBillingSettings.AddAsync(row, cancellationToken);
        }

        row.BreBKey = key;
        row.BreBKeyType = keyType;
        row.MerchantName = merchant.Length > 25 ? merchant[..25] : merchant;
        row.City = city.Length > 15 ? city[..15] : city;
        row.PostalCode = string.IsNullOrWhiteSpace(dto.PostalCode) ? null : dto.PostalCode.Trim();
        row.ReviewNotifyEmail = NormalizeNotifyEmail(dto.ReviewNotifyEmail);
        row.PayDisplayMode = display;
        await _db.SaveChangesAsync(cancellationToken);

        var pay = await ResolvePaySourceAsync(cancellationToken);
        var pending = await _db.HostSubscriptionInvoices.IgnoreQueryFilters()
            .Where(i => i.Status != HostSubscriptionInvoiceStatus.Paid)
            .ToListAsync(cancellationToken);
        foreach (var invoice in pending)
            invoice.QrPayload = TryBuildQr(pay, invoice.Amount, invoice.PaymentReference);
        await _db.SaveChangesAsync(cancellationToken);

        return MapPaySettings(pay);
    }

    private async Task<ResolvedPaySource> ResolvePaySourceAsync(CancellationToken cancellationToken)
    {
        var row = await _db.PlatformHostBillingSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (row is not null)
        {
            return new ResolvedPaySource(
                row.BreBKey,
                row.BreBKeyType,
                row.MerchantName,
                row.City,
                row.PostalCode,
                row.PayDisplayMode,
                row.ReviewNotifyEmail);
        }

        var cfg = _platform.HostBilling;
        var type = cfg.BreBKeyType is { } raw && Enum.IsDefined(typeof(BreBKeyType), raw)
            ? (BreBKeyType?)raw
            : null;
        return new ResolvedPaySource(
            string.IsNullOrWhiteSpace(cfg.BreBKey) ? null : cfg.BreBKey.Trim(),
            type,
            string.IsNullOrWhiteSpace(cfg.MerchantName) ? "Hinova" : cfg.MerchantName.Trim(),
            string.IsNullOrWhiteSpace(cfg.City) ? "Bogotá" : cfg.City.Trim(),
            cfg.PostalCode,
            HostBillingPayDisplayMode.Both,
            null);
    }

    private static string? TryBuildQr(ResolvedPaySource pay, decimal amount, string reference)
    {
        if (string.IsNullOrWhiteSpace(pay.BreBKey) || pay.BreBKeyType is not { } keyType)
            return null;

        try
        {
            return BreBQrPayload.Build(new BreBQrInput(
                pay.BreBKey,
                keyType,
                amount,
                pay.MerchantName,
                pay.City,
                pay.PostalCode,
                reference));
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static HostBillingPayDisplayMode ParseDisplay(string? value) =>
        Enum.TryParse<HostBillingPayDisplayMode>(value, ignoreCase: true, out var mode)
            ? mode
            : HostBillingPayDisplayMode.Both;

    private static HostBillingPaySettingsDto MapPaySettings(ResolvedPaySource pay) =>
        new()
        {
            BreBKey = pay.BreBKey,
            BreBKeyType = pay.BreBKeyType is { } t ? (int)t : null,
            MerchantName = pay.MerchantName,
            City = pay.City,
            PostalCode = pay.PostalCode,
            ReviewNotifyEmail = pay.ReviewNotifyEmail,
            PayDisplayMode = pay.DisplayMode.ToString(),
        };

    private static string? NormalizeNotifyEmail(string? value)
    {
        var email = value?.Trim();
        if (string.IsNullOrEmpty(email))
            return null;
        if (!email.Contains('@', StringComparison.Ordinal) || email.Length > 256)
            throw new InvalidOperationException("El correo de aviso no es válido.");
        return email;
    }

    private sealed record ResolvedPaySource(
        string? BreBKey,
        BreBKeyType? BreBKeyType,
        string MerchantName,
        string City,
        string? PostalCode,
        HostBillingPayDisplayMode DisplayMode,
        string? ReviewNotifyEmail);

    private async Task TrySendEmailsAsync(
        Guid tenantId,
        string tenantName,
        HostSubscriptionInvoice invoice,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (invoice.Status == HostSubscriptionInvoiceStatus.Paid)
            return;

        var kind = (HostBillingCalendar.ShouldSendOpeningEmail(today), invoice.OpeningEmailSentAtUtc is null) switch
        {
            (true, true) => 1,
            _ when HostBillingCalendar.ShouldSendDay6Email(today) && invoice.Day6EmailSentAtUtc is null => 6,
            _ when HostBillingCalendar.ShouldSendDay10Email(today) && invoice.Day10EmailSentAtUtc is null => 10,
            _ => 0,
        };
        if (kind == 0)
            return;

        var emails = await RecipientEmailsAsync(tenantId, cancellationToken);
        if (emails.Count == 0)
            return;

        var (subject, body) = ComposeEmail(kind, tenantName, invoice);
        foreach (var to in emails)
            await _email.SendAsync(to, subject, body, cancellationToken: cancellationToken);

        var now = _clock.UtcNow;
        if (kind == 1)
            invoice.OpeningEmailSentAtUtc = now;
        else if (kind == 6)
            invoice.Day6EmailSentAtUtc = now;
        else
            invoice.Day10EmailSentAtUtc = now;

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task TrySendReviewNoticeToHinovaAsync(
        Guid tenantId,
        HostSubscriptionInvoice invoice,
        CancellationToken cancellationToken)
    {
        var notify = await _db.PlatformHostBillingSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(s => s.CreatedAtUtc)
            .Select(s => s.ReviewNotifyEmail)
            .FirstOrDefaultAsync(cancellationToken);
        var recipients = new List<string>();
        if (!string.IsNullOrWhiteSpace(notify))
            recipients.Add(notify.Trim());
        else
        {
            recipients.AddRange(
                (_platform.AdminEmails ?? [])
                    .Select(e => e.Trim())
                    .Where(e => e.Length > 0));
        }

        recipients = recipients.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (recipients.Count == 0)
        {
            _logger.LogWarning("HOST review notice skipped: no review email configured");
            return;
        }

        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.Name, t.Slug })
            .FirstOrDefaultAsync(cancellationToken);
        var local = tenant?.Name ?? "Local";
        var slug = tenant?.Slug ?? "";
        var period = $"{invoice.PeriodMonth:00}/{invoice.PeriodYear}";
        var subject = $"HOST — {local} informó el pago ({period})";
        var body =
            $"El local {local} ({slug}) informó el pago de la membresía HOST.\n\n" +
            $"Período: {period}\nValor: ${invoice.Amount:N0}\nReferencia: {invoice.PaymentReference}\n\n" +
            "Revise el extracto en Consola Hinova y marque Pagada o Rechazar.";

        try
        {
            foreach (var to in recipients)
            {
                await _email.SendAsync(to, subject, body, cancellationToken: cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "HOST review notice email failed for tenant {TenantId}", tenantId);
        }
    }

    private async Task<HostSubscriptionInvoicePdfFile> BuildPdfFileAsync(
        HostSubscriptionInvoice invoice,
        CancellationToken cancellationToken)
    {
        var tenantName = await _db.Tenants.IgnoreQueryFilters()
            .Where(t => t.Id == invoice.TenantId)
            .Select(t => t.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "Local";
        var billing = await _db.TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId == invoice.TenantId)
            .Select(s => new
            {
                s.LegalName,
                s.TradeName,
                s.TaxId,
                s.AddressLine,
                s.City,
                s.Country,
                s.Phone,
            })
            .FirstOrDefaultAsync(cancellationToken);

        var pdf = QuestPdfHostSubscriptionInvoice.BuildPdf(new HostSubscriptionInvoicePdfModel
        {
            TenantName = tenantName,
            LegalName = string.IsNullOrWhiteSpace(billing?.LegalName) ? billing?.TradeName : billing.LegalName,
            TaxId = billing?.TaxId,
            AddressLine = billing?.AddressLine,
            City = billing?.City,
            Country = billing?.Country,
            Phone = billing?.Phone,
            PeriodYear = invoice.PeriodYear,
            PeriodMonth = invoice.PeriodMonth,
            Amount = invoice.Amount,
            PaymentReference = invoice.PaymentReference,
            Status = invoice.Status.ToString(),
        });

        return new HostSubscriptionInvoicePdfFile
        {
            Content = pdf,
            FileName = $"HOST-{invoice.PeriodYear}-{invoice.PeriodMonth:00}.pdf",
        };
    }

    private async Task TrySendPaidInvoiceEmailAsync(
        HostSubscriptionInvoice invoice,
        CancellationToken cancellationToken)
    {
        var emails = await RecipientEmailsAsync(invoice.TenantId, cancellationToken);
        if (emails.Count == 0)
        {
            _logger.LogWarning(
                "HOST invoice {InvoiceId} marked paid but no Membresía HOST emails for tenant {TenantId}",
                invoice.Id,
                invoice.TenantId);
            return;
        }

        var file = await BuildPdfFileAsync(invoice, cancellationToken);
        var period = $"{invoice.PeriodMonth:00}/{invoice.PeriodYear}";
        var tenantName = await _db.Tenants.IgnoreQueryFilters()
            .Where(t => t.Id == invoice.TenantId)
            .Select(t => t.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "Local";
        var attachments = new[]
        {
            new EmailAttachment
            {
                FileName = file.FileName,
                Content = file.Content,
                ContentType = "application/pdf",
            },
        };
        var subject = $"Cuenta de cobro HOST {period} — {tenantName}";
        var body =
            $"Adjunto la cuenta de cobro de la membresía HOST de {period} para {tenantName}.\n\nValor: ${invoice.Amount:N0}\nReferencia: {invoice.PaymentReference}\n\nHOST\nImplementado por HINOVA.CO";

        try
        {
            foreach (var to in emails)
            {
                await _email.SendAsync(
                    to,
                    subject,
                    body,
                    attachments: attachments,
                    cancellationToken: cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "HOST invoice {InvoiceId} is paid but the PDF email failed for tenant {TenantId}",
                invoice.Id,
                invoice.TenantId);
        }
    }

    private async Task<List<string>> RecipientEmailsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (!FeatureCatalog.IdsByCode.TryGetValue(FeatureCodes.BillingHostPay, out var featureId))
            return [];

        return await _db.TenantUserRoles.IgnoreQueryFilters()
            .Where(tur => tur.TenantId == tenantId && tur.TenantUser.IsActive)
            .Where(tur => _db.RoleFeatures.IgnoreQueryFilters()
                .Any(rf => rf.TenantId == tenantId && rf.RoleId == tur.RoleId && rf.FeatureId == featureId))
            .Select(tur => tur.TenantUser.User.Email)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private (string Subject, string Body) ComposeEmail(int day, string tenantName, HostSubscriptionInvoice invoice)
    {
        var period = $"{invoice.PeriodMonth:00}/{invoice.PeriodYear}";
        var payUrl = $"{_emailOptions.PublicAppBaseUrl.TrimEnd('/')}/settings/host-payment";
        var amount = invoice.Amount.ToString("N0");
        var subject = day switch
        {
            1 => $"HOST — membresía {period} lista para pagar",
            6 => $"HOST — recordatorio de membresía {period}",
            _ => $"HOST — recordatorio: mañana se pausa el acceso si la membresía sigue pendiente ({period})",
        };
        var intro = day switch
        {
            1 => $"Ya está disponible la membresía HOST de {period} para {tenantName}.",
            6 => $"La membresía HOST de {period} ({tenantName}) sigue pendiente.",
            _ => $"Mañana a las 00:00 (Colombia) se pausa el acceso a HOST para {tenantName} si la membresía {period} no está pagada o en revisión.",
        };
        var body =
            $"{intro}\n\nValor: ${amount}\nReferencia: {invoice.PaymentReference}\nPagar en: {payUrl}\n\nPlazo de pago: del 1 al 5. Avisos en el sistema: del 6 al 10.";
        return (subject, body);
    }

    private static HostBillingInvoiceDto MapInvoice(
        HostSubscriptionInvoice invoice,
        DateOnly today,
        ResolvedPaySource? pay = null,
        bool forPayer = true)
    {
        var display = pay?.DisplayMode ?? HostBillingPayDisplayMode.Both;
        var showQr = forPayer && display is HostBillingPayDisplayMode.Qr or HostBillingPayDisplayMode.Both;
        var showKey = forPayer && display is HostBillingPayDisplayMode.Key or HostBillingPayDisplayMode.Both;
        return new HostBillingInvoiceDto
        {
            Id = invoice.Id,
            PeriodYear = invoice.PeriodYear,
            PeriodMonth = invoice.PeriodMonth,
            Amount = invoice.Amount,
            PaymentReference = invoice.PaymentReference,
            QrPayload = showQr ? invoice.QrPayload : null,
            PayKey = showKey ? pay?.BreBKey : null,
            PayKeyTypeLabel = showKey ? KeyTypeLabel(pay?.BreBKeyType) : null,
            PayDisplayMode = display.ToString(),
            Status = invoice.Status.ToString(),
            ShowInAppReminder = invoice.Status == HostSubscriptionInvoiceStatus.Pending
                && HostBillingCalendar.ShowInAppReminder(today),
            IsLocked = HostBillingCalendar.InvoiceLocksAccess(
                invoice.Status,
                invoice.PeriodYear,
                invoice.PeriodMonth,
                today),
            SubmittedForReviewAtUtc = invoice.SubmittedForReviewAtUtc,
            PaidAtUtc = invoice.PaidAtUtc,
        };
    }

    private static string? KeyTypeLabel(BreBKeyType? type) =>
        type switch
        {
            BreBKeyType.Identification => "Identificación",
            BreBKeyType.Phone => "Celular",
            BreBKeyType.Email => "Correo",
            BreBKeyType.Alphanumeric => "Alfanumérica",
            BreBKeyType.Merchant => "Código de comercio",
            _ => null,
        };

    private static string? TrimNote(string? note)
    {
        var value = note?.Trim();
        return string.IsNullOrEmpty(value) ? null : value[..Math.Min(value.Length, 500)];
    }
}
