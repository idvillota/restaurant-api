namespace Restaurant.Application.Features.HostBilling;

public sealed class HostBillingAccessDto
{
    public bool IsLocked { get; init; }
    public bool ShowInAppReminder { get; init; }
    public bool CanOpenPaymentPage { get; init; }
    public string? Message { get; init; }
    public int? PeriodYear { get; init; }
    public int? PeriodMonth { get; init; }
    public string? Status { get; init; }
}

public sealed class HostSubscriptionInvoicePdfFile
{
    public required byte[] Content { get; init; }
    public required string FileName { get; init; }
}

public sealed class HostBillingInvoiceDto
{
    public Guid Id { get; init; }
    public int PeriodYear { get; init; }
    public int PeriodMonth { get; init; }
    public decimal Amount { get; init; }
    public string PaymentReference { get; init; } = string.Empty;
    public string? QrPayload { get; init; }
    public string? PayKey { get; init; }
    public string? PayKeyTypeLabel { get; init; }
    public string PayDisplayMode { get; init; } = "Both";
    public string Status { get; init; } = string.Empty;
    public bool ShowInAppReminder { get; init; }
    public bool IsLocked { get; init; }
    public DateTime? SubmittedForReviewAtUtc { get; init; }
    public DateTime? PaidAtUtc { get; init; }
}

public sealed class PlatformHostBillingRowDto
{
    public Guid TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public string TenantSlug { get; init; } = string.Empty;
    public decimal MonthlyHostFee { get; init; }
    public bool IsActive { get; init; }
    public HostBillingInvoiceDto? CurrentInvoice { get; init; }
    public bool IsLocked { get; init; }
}

public sealed class UpdateTenantHostFeeDto
{
    public decimal MonthlyHostFee { get; set; }
}

public sealed class HostBillingReviewNoteDto
{
    public string? Note { get; set; }
}

public sealed class HostBillingPaySettingsDto
{
    public string? BreBKey { get; init; }
    public int? BreBKeyType { get; init; }
    public string MerchantName { get; init; } = "Hinova";
    public string City { get; init; } = "Bogota";
    public string? PostalCode { get; init; }
    public string? ReviewNotifyEmail { get; init; }
    public string PayDisplayMode { get; init; } = "Both";
}

public sealed class UpdateHostBillingPaySettingsDto
{
    public string? BreBKey { get; set; }
    public int? BreBKeyType { get; set; }
    public string MerchantName { get; set; } = "Hinova";
    public string City { get; set; } = "Bogota";
    public string? PostalCode { get; set; }
    public string? ReviewNotifyEmail { get; set; }
    public string PayDisplayMode { get; set; } = "Both";
}
