namespace Restaurant.Infrastructure.Authorization;

public static class SystemRoles
{
    public const string Administrator = "Administrator";
    public const string Manager = "Manager";
    public const string Waitress = "Waitress";
    public const string Cashier = "Cashier";

    /// <summary>Legacy name kept for migrating existing databases.</summary>
    public const string Owner = "Owner";

    /// <summary>Legacy name kept for migrating existing databases.</summary>
    public const string Staff = "Staff";

    public static IReadOnlyList<string> All { get; } =
        [Administrator, Manager, Waitress, Cashier];

    /// <summary>Administrator Gral. (and legacy Owner). Not Manager (“Administrator”).</summary>
    public static bool IsGeneralAdministrator(IEnumerable<string>? roleNames) =>
        roleNames is not null &&
        roleNames.Any(name =>
            string.Equals(name, Administrator, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, Owner, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Administrator Gral. and the role labeled Administrator (Manager). Not Cashier or Waitress.
    /// </summary>
    public static bool CanChargeOnOpenShift(IEnumerable<string>? roleNames) =>
        IsGeneralAdministrator(roleNames) ||
        (roleNames is not null &&
         roleNames.Any(name => string.Equals(name, Manager, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Paid-bill archive / reprint. Same roles as <see cref="CanChargeOnOpenShift"/>.</summary>
    public static bool CanAccessPaidBillArchive(IEnumerable<string>? roleNames) =>
        CanChargeOnOpenShift(roleNames);
}
