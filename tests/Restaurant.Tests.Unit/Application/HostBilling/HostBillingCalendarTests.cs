using Restaurant.Application.Features.HostBilling;
using Restaurant.Domain.Enums;

namespace Restaurant.Tests.Unit.Application.HostBilling;

public sealed class HostBillingCalendarTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void In_app_reminder_is_days_6_to_10(int day, bool expected)
    {
        var today = new DateOnly(2026, 12, day);
        Assert.Equal(expected, HostBillingCalendar.ShowInAppReminder(today));
    }

    [Fact]
    public void Emails_only_on_1_6_and_10()
    {
        Assert.True(HostBillingCalendar.ShouldSendOpeningEmail(new DateOnly(2026, 1, 1)));
        Assert.True(HostBillingCalendar.ShouldSendDay6Email(new DateOnly(2026, 1, 6)));
        Assert.True(HostBillingCalendar.ShouldSendDay10Email(new DateOnly(2026, 1, 10)));
        Assert.False(HostBillingCalendar.ShouldSendOpeningEmail(new DateOnly(2026, 1, 2)));
        Assert.False(HostBillingCalendar.ShouldSendDay6Email(new DateOnly(2026, 1, 7)));
    }

    [Fact]
    public void Lock_starts_on_the_11th_for_pending_current_month()
    {
        var today = new DateOnly(2026, 12, 11);
        Assert.True(HostBillingCalendar.InvoiceLocksAccess(
            HostSubscriptionInvoiceStatus.Pending, 2026, 12, today));
        Assert.False(HostBillingCalendar.InvoiceLocksAccess(
            HostSubscriptionInvoiceStatus.Pending, 2026, 12, new DateOnly(2026, 12, 10)));
    }

    [Fact]
    public void In_review_and_paid_never_lock()
    {
        var today = new DateOnly(2026, 12, 20);
        Assert.False(HostBillingCalendar.InvoiceLocksAccess(
            HostSubscriptionInvoiceStatus.InReview, 2026, 12, today));
        Assert.False(HostBillingCalendar.InvoiceLocksAccess(
            HostSubscriptionInvoiceStatus.Paid, 2026, 12, today));
    }

    [Fact]
    public void Unpaid_previous_month_stays_locked()
    {
        Assert.True(HostBillingCalendar.InvoiceLocksAccess(
            HostSubscriptionInvoiceStatus.Pending, 2026, 11, new DateOnly(2026, 12, 3)));
    }
}
