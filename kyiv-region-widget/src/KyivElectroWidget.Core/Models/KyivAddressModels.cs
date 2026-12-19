using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using KyivElectroWidget.Core.Regions;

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
    string ResolvedQueue,
    int? CityId = null,
    string? CityName = null);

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
    CityAddressDisplayMode AddressDisplayMode = CityAddressDisplayMode.AddressAndGroup,
    int? CityId = null,
    string? CityName = null)
{
    public bool IsCityAddress =>
        RegionCatalog.GetById(ProviderId).YasnoAddress is not null &&
        !string.IsNullOrWhiteSpace(StreetName) &&
        !string.IsNullOrWhiteSpace(HouseName);

    public bool IsCherkasy =>
        string.Equals(ProviderId, "cherkasy", StringComparison.OrdinalIgnoreCase);

    public string ShortAddressOrGroup
    {
        get
        {
            var region = RegionCatalog.GetById(ProviderId);
            if (!IsCityAddress)
                return $"{region.ShortBadgePrefix} {SubQueue}";

            return AddressDisplayMode switch
            {
                CityAddressDisplayMode.GroupOnly => $"{region.ShortBadgePrefix} {SubQueue}",
                CityAddressDisplayMode.AddressOnly => ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!),
                _ => $"{ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!)} ({SubQueue})"
            };
        }
    }

    public string TaskbarLabel => !string.IsNullOrWhiteSpace(CustomLabel)
        ? CustomLabel.Trim()
        : ShortAddressOrGroup;

    public string ChipTitle => TaskbarLabel;

    public string PopupHeaderTitle
    {
        get
        {
            var region = RegionCatalog.GetById(ProviderId);
            string details;
            if (IsCityAddress)
            {
                string fullAddress = ShortAddressFormatter.FormatFullAddress(StreetName!, HouseName!, CityName);
                details = AddressDisplayMode switch
                {
                    CityAddressDisplayMode.GroupOnly => $"{region.QueueUnitSingular} {SubQueue}",
                    CityAddressDisplayMode.AddressOnly => fullAddress,
                    _ => $"{fullAddress} ({region.QueueUnitShort} {SubQueue})"
                };
            }
            else
            {
                details = $"{region.QueueUnitSingular} {SubQueue}";
            }

            return !string.IsNullOrWhiteSpace(CustomLabel)
                ? $"{CustomLabel.Trim()} • {details}"
                : details;
        }
    }

    public string PopupFullToolTip
    {
        get
        {
            var region = RegionCatalog.GetById(ProviderId);
            string details = IsCityAddress
                ? $"{ShortAddressFormatter.FormatFullAddress(StreetName!, HouseName!, CityName)}\nГрупа відключень: {SubQueue} ({region.OperatorName})"
                : $"{region.RegionName} — {region.QueueUnitSingular} {SubQueue} ({region.OperatorName})";

            return !string.IsNullOrWhiteSpace(CustomLabel)
                ? $"{CustomLabel.Trim()}\n{details}"
                : details;
        }
    }

    public string MenuTitle
    {
        get
        {
            var region = RegionCatalog.GetById(ProviderId);
            string details;
            if (IsCityAddress)
            {
                details = AddressDisplayMode switch
                {
                    CityAddressDisplayMode.GroupOnly => $"{region.MenuRegionLabel}, {region.QueueUnitShort} {SubQueue}",
                    CityAddressDisplayMode.AddressOnly => ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!),
                    _ => $"{ShortAddressFormatter.FormatCompactTaskbarLabel(StreetName!, HouseName!)} ({region.QueueUnitShort} {SubQueue})"
                };
            }
            else
            {
                details = $"{region.MenuRegionLabel}, {region.QueueUnitShort} {SubQueue}";
            }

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

    public static string FormatFullAddress(string streetName, string houseName, string? cityName = null)
    {
        string s = (streetName ?? string.Empty).Trim();
        string h = (houseName ?? string.Empty).Trim();
        string streetHouse = string.IsNullOrWhiteSpace(h)
            ? s
            : string.IsNullOrWhiteSpace(s)
                ? h
                : $"{s}, {h}";

        string c = (cityName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(c))
            return streetHouse;

        return string.IsNullOrWhiteSpace(streetHouse) ? c : $"{c}, {streetHouse}";
    }
}
