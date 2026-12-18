using System.Text.RegularExpressions;

namespace KyivElectroWidget.Core.Models;

public sealed record AddressLookupItem(int Id, string Value);

public sealed record ResolvedAddressGroup(int Group, int Subgroup)
{
    public string QueueCode => $"{Group}.{Subgroup}";
}

public sealed record SavedKyivAddress(
    int StreetId,
    string StreetName,
    int HouseId,
    string HouseName,
    string ResolvedQueue);

public static partial class ShortAddressFormatter
{
    [GeneratedRegex(@"^(?:вул\.|вулиця|пр-т\.?|просп\.|проспект|бульв\.|б-р\.?|бульвар|пров\.|провулок|пл\.|площа|шосе|наб\.|набережна|узвіз|алея|тупик)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingStreetPrefixRegex();

    public static string FormatCompactTaskbarLabel(string streetName, string houseName)
    {
        string cleanStreet = LeadingStreetPrefixRegex().Replace((streetName ?? string.Empty).Trim(), string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanStreet))
        {
            cleanStreet = (streetName ?? string.Empty).Trim();
        }

        if (cleanStreet.Length > 18)
        {
            cleanStreet = cleanStreet[..17].TrimEnd() + "…";
        }

        string cleanHouse = (houseName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanHouse))
            return cleanStreet;

        return $"{cleanStreet} {cleanHouse}";
    }

    public static string FormatFullAddress(string streetName, string houseName)
    {
        string s = (streetName ?? string.Empty).Trim();
        string h = (houseName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(h))
            return s;
        if (string.IsNullOrWhiteSpace(s))
            return h;
        return $"{s}, {h}";
    }
}
