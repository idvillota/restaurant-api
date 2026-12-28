using Restaurant.Domain.Common;
using Restaurant.Domain.Enums;

namespace Restaurant.Domain.Entities;

public class HostSubscriptionInvoice : EntityBase, ITenantScoped
{
    public Guid TenantId { get; set; }
    public int PeriodYear { get; set; }
    public int PeriodMonth { get; set; }
    public decimal Amount { get; set; }
    public string PaymentReference { get; set; } = string.Empty;
    public string? QrPayload { get; set; }
    public HostSubscriptionInvoiceStatus Status { get; set; } = HostSubscriptionInvoiceStatus.Pending;

    public DateTime? SubmittedForReviewAtUtc { get; set; }
    public Guid? SubmittedByUserId { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public string? ReviewNote { get; set; }

    public DateTime? OpeningEmailSentAtUtc { get; set; }
    public DateTime? Day6EmailSentAtUtc { get; set; }
    public DateTime? Day10EmailSentAtUtc { get; set; }

    public Tenant Tenant { get; set; } = null!;
}
