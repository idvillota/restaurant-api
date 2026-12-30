using Restaurant.Domain.Common;
using Restaurant.Domain.Enums;

namespace Restaurant.Domain.Entities;

/// <summary>Singleton row: Hinova Bre-B key and how restaurants see Membresía HOST.</summary>
public class PlatformHostBillingSettings : EntityBase
{
    public string? BreBKey { get; set; }
    public BreBKeyType? BreBKeyType { get; set; }
    public string MerchantName { get; set; } = "Hinova";
    public string City { get; set; } = "Bogotá";
    public string? PostalCode { get; set; }
    public string? ReviewNotifyEmail { get; set; }
    public HostBillingPayDisplayMode PayDisplayMode { get; set; } = HostBillingPayDisplayMode.Both;
}
