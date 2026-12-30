namespace Restaurant.Application.Features.HostBilling;

/// <summary>
/// HOST membership payment reference: tenant slug alias plus MMYY.
/// Letters and digits only, at most 18 characters, so it fits the Bre-B QR.
/// </summary>
public static class HostPaymentReference
{
    public const int MaxLength = 18;
    public const int PeriodLength = 4;
    public const int MaxAliasLength = MaxLength - PeriodLength;

    public static string Build(string? slug, int year, int month, string? disambiguator = null)
    {
        var period = $"{month:00}{year % 100:00}";
        var alias = Clean(slug);
        if (alias.Length == 0)
            alias = "host";

        var extra = Clean(disambiguator);
        if (extra.Length > 2)
            extra = extra[..2];

        var room = MaxAliasLength - extra.Length;
        if (alias.Length > room)
            alias = alias[..room];

        return alias + extra + period;
    }

    public static bool IsLegacy(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference) || reference.Length != 15)
            return false;
        if (reference[0] is not ('H' or 'h'))
            return false;
        for (var i = 1; i <= 4; i++)
        {
            if (!char.IsAsciiDigit(reference[i]))
                return false;
        }
        for (var i = 5; i < reference.Length; i++)
        {
            if (!char.IsAsciiHexDigit(reference[i]))
                return false;
        }
        return true;
    }

    private static string Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return new string(value.Where(char.IsAsciiLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }
}
