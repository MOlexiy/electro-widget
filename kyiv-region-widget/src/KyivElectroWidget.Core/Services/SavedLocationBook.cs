using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Services;

public sealed record LocationRemovalResult(
    bool Removed,
    string? NewActiveLocationId,
    string NewProviderMode,
    string NewSubQueue);

public static class SavedLocationBook
{
    public static SavedLocationProfile? TryMigrateLegacyCityAddress(
        List<SavedLocationProfile> locations,
        string? providerMode,
        int? cityStreetId,
        string? cityStreetName,
        int? cityHouseId,
        string? cityHouseName,
        string? cityResolvedQueue,
        ref string? activeLocationId)
    {
        if (locations.Count > 0)
            return null;

        if (cityStreetId is not > 0 ||
            cityHouseId is not > 0 ||
            string.IsNullOrWhiteSpace(cityStreetName) ||
            string.IsNullOrWhiteSpace(cityHouseName) ||
            !SubQueueId.IsValid(cityResolvedQueue))
        {
            return null;
        }

        var migrated = new SavedLocationProfile(
            Id: Guid.NewGuid().ToString("N"),
            CustomLabel: null,
            ProviderId: "kyiv-city",
            SubQueue: SubQueueId.Normalize(cityResolvedQueue!),
            StreetId: cityStreetId,
            StreetName: cityStreetName.Trim(),
            HouseId: cityHouseId,
            HouseName: cityHouseName.Trim());

        locations.Add(migrated);

        if (string.Equals(providerMode, "kyiv-city", StringComparison.OrdinalIgnoreCase))
        {
            activeLocationId = migrated.Id;
        }

        return migrated;
    }

    public static SavedLocationProfile Upsert(List<SavedLocationProfile> locations, SavedLocationProfile candidate)
    {
        string id = string.IsNullOrWhiteSpace(candidate.Id)
            ? Guid.NewGuid().ToString("N")
            : candidate.Id.Trim();

        string providerId = string.Equals(candidate.ProviderId, "kyiv-city", StringComparison.OrdinalIgnoreCase)
            ? "kyiv-city"
            : "kyiv";

        string? label = string.IsNullOrWhiteSpace(candidate.CustomLabel)
            ? null
            : candidate.CustomLabel.Trim();

        var normalized = candidate with
        {
            Id = id,
            CustomLabel = label,
            ProviderId = providerId,
            SubQueue = SubQueueId.Normalize(candidate.SubQueue),
            StreetName = candidate.StreetName?.Trim(),
            HouseName = candidate.HouseName?.Trim()
        };

        int existingIndex = locations.FindIndex(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        if (existingIndex >= 0)
        {
            locations[existingIndex] = normalized;
        }
        else
        {
            locations.Add(normalized);
        }

        return normalized;
    }

    public static LocationRemovalResult Remove(
        List<SavedLocationProfile> locations,
        string? currentActiveId,
        string currentProviderMode,
        string currentSubQueue,
        string removeId,
        string fallbackDefaultQueue = "5.1")
    {
        int removedCount = locations.RemoveAll(x => string.Equals(x.Id, removeId, StringComparison.OrdinalIgnoreCase));
        if (removedCount == 0)
        {
            return new LocationRemovalResult(false, currentActiveId, currentProviderMode, currentSubQueue);
        }

        if (!string.Equals(currentActiveId, removeId, StringComparison.OrdinalIgnoreCase))
        {
            return new LocationRemovalResult(true, currentActiveId, currentProviderMode, currentSubQueue);
        }

        if (locations.Count > 0)
        {
            var next = locations[0];
            return new LocationRemovalResult(true, next.Id, next.ProviderId, next.SubQueue);
        }

        return new LocationRemovalResult(true, null, "kyiv", fallbackDefaultQueue);
    }
}
