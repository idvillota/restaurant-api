using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.HostBilling;

namespace Restaurant.Infrastructure.Services;

public sealed class HostBillingClock : IHostBillingClock
{
    public DateTime UtcNow => DateTime.UtcNow;

    public TimeZoneInfo ResolveZone(string? timeZoneId)
    {
        foreach (var id in new[] { timeZoneId, HostBillingCalendar.DefaultTimeZoneId, "SA Pacific Standard Time" })
        {
            if (string.IsNullOrWhiteSpace(id))
                continue;
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id.Trim());
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }
}
