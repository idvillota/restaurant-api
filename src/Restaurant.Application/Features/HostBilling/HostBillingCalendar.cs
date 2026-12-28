using Restaurant.Domain.Enums;

namespace Restaurant.Application.Features.HostBilling;

/// <summary>
/// HOST subscription calendar in the restaurant's local civil date (Colombia).
/// Pay days 1–5, in-app reminders 6–10, emails on 1 / 6 / 10, lock from the 11th 00:00.
/// </summary>
public static class HostBillingCalendar
{
    public const string DefaultTimeZoneId = "America/Bogota";

    public static DateOnly ToLocalDate(DateTime utcNow, TimeZoneInfo zone)
    {
        var utc = utcNow.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)
            : utcNow.ToUniversalTime();
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        return DateOnly.FromDateTime(local);
    }

    public static bool ShowInAppReminder(DateOnly today) => today.Day is >= 6 and <= 10;

    public static bool ShouldSendOpeningEmail(DateOnly today) => today.Day == 1;

    public static bool ShouldSendDay6Email(DateOnly today) => today.Day == 6;

    public static bool ShouldSendDay10Email(DateOnly today) => today.Day == 10;

    public static bool PeriodIsOverdue(int periodYear, int periodMonth, DateOnly today)
    {
        var periodStart = new DateOnly(periodYear, periodMonth, 1);
        var currentStart = new DateOnly(today.Year, today.Month, 1);
        if (periodStart < currentStart)
            return true;
        if (periodStart > currentStart)
            return false;
        return today.Day >= 11;
    }

    public static bool InvoiceLocksAccess(
        HostSubscriptionInvoiceStatus status,
        int periodYear,
        int periodMonth,
        DateOnly today)
    {
        if (status is HostSubscriptionInvoiceStatus.Paid or HostSubscriptionInvoiceStatus.InReview)
            return false;
        return PeriodIsOverdue(periodYear, periodMonth, today);
    }
}
