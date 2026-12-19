using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Regions;

namespace KyivElectroWidget.Core.Services;

public sealed record LocationRemovalResult(
    bool Removed,
    string? NewActiveLocationId,
    string NewProviderMode,
    string NewSubQueue);

public static class SavedLocationBook
{
    public static string NormalizeProviderId(string? providerId) =>
        RegionCatalog.NormalizeProviderId(providerId);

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
            HouseName: cityHouseName.Trim(),
            IsPrimary: true);

        locations.Add(migrated);

        if (string.Equals(providerMode, "kyiv-city", StringComparison.OrdinalIgnoreCase))
        {
            activeLocationId = migrated.Id;
        }

        return migrated;
    }

    public static SavedLocationProfile EnsurePrimaryLocation(
        List<SavedLocationProfile> locations,
        string? currentProviderMode,
        string? currentSubQueue,
        int? cityStreetId,
        string? cityStreetName,
        int? cityHouseId,
        string? cityHouseName,
        string? cityResolvedQueue,
        ref string? activeLocationId)
    {
        string fallbackQueue = SubQueueId.IsValid(currentSubQueue)
            ? SubQueueId.Normalize(currentSubQueue!)
            : "5.1";

        if (locations.Count == 0)
        {
            SavedLocationProfile created;
            if (string.Equals(currentProviderMode, "kyiv-city", StringComparison.OrdinalIgnoreCase) &&
                cityStreetId is > 0 &&
                cityHouseId is > 0 &&
                !string.IsNullOrWhiteSpace(cityStreetName) &&
                !string.IsNullOrWhiteSpace(cityHouseName) &&
                SubQueueId.IsValid(cityResolvedQueue))
            {
                created = new SavedLocationProfile(
                    Id: Guid.NewGuid().ToString("N"),
                    CustomLabel: null,
                    ProviderId: "kyiv-city",
                    SubQueue: SubQueueId.Normalize(cityResolvedQueue!),
                    StreetId: cityStreetId,
                    StreetName: cityStreetName.Trim(),
                    HouseId: cityHouseId,
                    HouseName: cityHouseName.Trim(),
                    IsPrimary: true);
            }
            else
            {
                string normProvider = NormalizeProviderId(currentProviderMode);
                var region = RegionCatalog.GetById(normProvider);
                string validQueue = RegionCatalog.IsValidQueueForRegion(normProvider, fallbackQueue)
                    ? fallbackQueue
                    : region.DefaultSubQueue;

                created = new SavedLocationProfile(
                    Id: Guid.NewGuid().ToString("N"),
                    CustomLabel: null,
                    ProviderId: normProvider,
                    SubQueue: validQueue,
                    IsPrimary: true);
            }

            locations.Add(created);
            activeLocationId = created.Id;
            return created;
        }

        int primaryIndex = locations.FindIndex(x => x.IsPrimary);
        if (primaryIndex >= 0)
        {
            for (int i = 0; i < locations.Count; i++)
            {
                if (i != primaryIndex && locations[i].IsPrimary)
                {
                    locations[i] = locations[i] with { IsPrimary = false };
                }
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(activeLocationId))
            {
                string normProvider = NormalizeProviderId(currentProviderMode);
                var region = RegionCatalog.GetById(normProvider);
                string validQueue = RegionCatalog.IsValidQueueForRegion(normProvider, fallbackQueue)
                    ? fallbackQueue
                    : region.DefaultSubQueue;

                var inserted = new SavedLocationProfile(
                    Id: Guid.NewGuid().ToString("N"),
                    CustomLabel: null,
                    ProviderId: normProvider,
                    SubQueue: validQueue,
                    IsPrimary: true);
                locations.Insert(0, inserted);
                activeLocationId = inserted.Id;
                primaryIndex = 0;
            }
            else
            {
                locations[0] = locations[0] with { IsPrimary = true };
                primaryIndex = 0;
            }
        }

        string? currentActive = activeLocationId;
        bool activeExists = !string.IsNullOrWhiteSpace(currentActive) &&
                            locations.Any(x => string.Equals(x.Id, currentActive, StringComparison.OrdinalIgnoreCase));
        if (!activeExists)
        {
            activeLocationId = locations[primaryIndex].Id;
        }

        return locations[primaryIndex];
    }

    public static bool SetPrimary(List<SavedLocationProfile> locations, string locationId)
    {
        int targetIndex = locations.FindIndex(x => string.Equals(x.Id, locationId, StringComparison.OrdinalIgnoreCase));
        if (targetIndex < 0)
            return false;

        for (int i = 0; i < locations.Count; i++)
        {
            bool shouldBePrimary = i == targetIndex;
            if (locations[i].IsPrimary != shouldBePrimary)
            {
                locations[i] = locations[i] with { IsPrimary = shouldBePrimary };
            }
        }

        return true;
    }

    public static SavedLocationProfile Upsert(List<SavedLocationProfile> locations, SavedLocationProfile candidate)
    {
        string id = string.IsNullOrWhiteSpace(candidate.Id)
            ? Guid.NewGuid().ToString("N")
            : candidate.Id.Trim();

        string providerId = NormalizeProviderId(candidate.ProviderId);

        string? label = string.IsNullOrWhiteSpace(candidate.CustomLabel)
            ? null
            : candidate.CustomLabel.Trim();

        int existingIndex = locations.FindIndex(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        bool isPrimary = candidate.IsPrimary ||
                         locations.Count == 0 ||
                         (existingIndex >= 0 && locations[existingIndex].IsPrimary);

        if (isPrimary)
        {
            for (int i = 0; i < locations.Count; i++)
            {
                if (i != existingIndex && locations[i].IsPrimary)
                {
                    locations[i] = locations[i] with { IsPrimary = false };
                }
            }
        }

        var region = RegionCatalog.GetById(providerId);
        bool supportsAddress = region.YasnoAddress is not null &&
                               !string.IsNullOrWhiteSpace(candidate.StreetName) &&
                               !string.IsNullOrWhiteSpace(candidate.HouseName);
        string normalizedQueue = RegionCatalog.IsValidQueueForRegion(providerId, candidate.SubQueue)
            ? SubQueueId.Normalize(candidate.SubQueue)
            : region.DefaultSubQueue;

        var normalized = candidate with
        {
            Id = id,
            CustomLabel = label,
            ProviderId = providerId,
            SubQueue = normalizedQueue,
            CityId = supportsAddress ? candidate.CityId : null,
            CityName = supportsAddress ? candidate.CityName?.Trim() : null,
            StreetId = supportsAddress ? candidate.StreetId : null,
            StreetName = supportsAddress ? candidate.StreetName?.Trim() : null,
            HouseId = supportsAddress ? candidate.HouseId : null,
            HouseName = supportsAddress ? candidate.HouseName?.Trim() : null,
            IsPrimary = isPrimary,
            AddressDisplayMode = supportsAddress
                ? candidate.AddressDisplayMode
                : CityAddressDisplayMode.AddressAndGroup
        };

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

        if (locations.Count > 0 && !locations.Any(x => x.IsPrimary))
        {
            locations[0] = locations[0] with { IsPrimary = true };
        }

        if (!string.Equals(currentActiveId, removeId, StringComparison.OrdinalIgnoreCase))
        {
            return new LocationRemovalResult(true, currentActiveId, currentProviderMode, currentSubQueue);
        }

        if (locations.Count > 0)
        {
            var next = locations.FirstOrDefault(x => x.IsPrimary) ?? locations[0];
            return new LocationRemovalResult(true, next.Id, next.ProviderId, next.SubQueue);
        }

        string fallbackProvider = string.Equals(currentProviderMode, "kyiv-city", StringComparison.OrdinalIgnoreCase)
            ? "kyiv"
            : NormalizeProviderId(currentProviderMode);
        var fallbackRegion = RegionCatalog.GetById(fallbackProvider);
        string fallbackQueue = RegionCatalog.IsValidQueueForRegion(fallbackProvider, fallbackDefaultQueue)
            ? SubQueueId.Normalize(fallbackDefaultQueue)
            : fallbackRegion.DefaultSubQueue;
        return new LocationRemovalResult(true, null, fallbackProvider, fallbackQueue);
    }
}
