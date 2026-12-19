using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace KyivElectroWidget.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CityAddressDisplayMode
{
    AddressAndGroup = 0,
    GroupOnly = 1,
    AddressOnly = 2
}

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

public sealed record SavedLocationProfile(
    string Id,
    string? CustomLabel,
    string ProviderId,
    string SubQueue,
    int? StreetId = null,
    string? StreetName = null,
    int? HouseId = null,
    string? HouseName = null,
    bool IsPrimary = false,
    CityAddressDisplayMode AddressDisplayMode = CityAddressDisplayMode.AddressAndGroup)
{
    public bool IsCityAddress =>
        string.Equals(ProviderId, "kyiv-city", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(StreetName) &&
        !string.IsNullOrWhiteSpace(HouseName);

    public bool IsCherkasy =>
        string.Equals(ProviderId, "cherkasy", StringComparison.OrdinalIgnoreCase);

    public string ShortAddressOrGroup => IsCityAddress
        ? AddressDisplayMode switch
        {
            CityAddressDisplayMode.GroupOnly => $"Київ {SubQueue}",
            CityAddressDisplayMode.AddressOnly => ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!),
            _ => $"{ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!)} ({SubQueue})"
        }
        : IsCherkasy
            ? $"Черкаси {SubQueue}"
            : $"Крем {SubQueue}";

    public string TaskbarLabel => !string.IsNullOrWhiteSpace(CustomLabel)
        ? CustomLabel.Trim()
        : ShortAddressOrGroup;

    public string ChipTitle => TaskbarLabel;

    public string PopupHeaderTitle
    {
        get
        {
            string details = IsCityAddress
                ? AddressDisplayMode switch
                {
                    CityAddressDisplayMode.GroupOnly => $"Група {SubQueue}",
                    CityAddressDisplayMode.AddressOnly => ShortAddressFormatter.FormatFullAddress(StreetName!, HouseName!),
                    _ => $"{ShortAddressFormatter.FormatFullAddress(StreetName!, HouseName!)} (гр. {SubQueue})"
                }
                : IsCherkasy
                    ? $"Черга {SubQueue}"
                    : $"Група {SubQueue}";

            return !string.IsNullOrWhiteSpace(CustomLabel)
                ? $"{CustomLabel.Trim()} • {details}"
                : details;
        }
    }

    public string PopupFullToolTip
    {
        get
        {
            string details = IsCityAddress
                ? $"{ShortAddressFormatter.FormatFullAddress(StreetName!, HouseName!)}\nГрупа відключень: {SubQueue} (ДТЕК КЕМ)"
                : IsCherkasy
                    ? $"Черкаська область — Черга {SubQueue} (АТ «Черкасиобленерго»)"
                    : $"Київська область — Група {SubQueue} (ДТЕК КРЕМ)";

            return !string.IsNullOrWhiteSpace(CustomLabel)
                ? $"{CustomLabel.Trim()}\n{details}"
                : details;
        }
    }

    public string MenuTitle
    {
        get
        {
            string details = IsCityAddress
                ? AddressDisplayMode switch
                {
                    CityAddressDisplayMode.GroupOnly => $"м. Київ, гр. {SubQueue}",
                    CityAddressDisplayMode.AddressOnly => ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!),
                    _ => $"{ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!)} (гр. {SubQueue})"
                }
                : IsCherkasy
                    ? $"Черкаси, ч. {SubQueue}"
                    : $"Київська обл., гр. {SubQueue}";

            return !string.IsNullOrWhiteSpace(CustomLabel)
                ? $"{CustomLabel.Trim()} — {details}"
                : details;
        }
    }

    public string ListTitle => IsPrimary ? $"★ Основна: {MenuTitle}" : MenuTitle;

    public string FormatTooltip(PowerStatusSnapshot snapshot) =>
        $"{PopupHeaderTitle}\n{snapshot.Headline} — {snapshot.Subtitle}";
}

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
