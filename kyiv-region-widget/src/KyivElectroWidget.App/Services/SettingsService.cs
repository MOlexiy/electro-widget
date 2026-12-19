using System.IO;
using System.Text.Json;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Regions;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App.Services;

public sealed class AppSettings
{
    public string ProviderMode { get; set; } = "kyiv";
    public string SubQueue { get; set; } = "5.1";
    public string? ActiveLocationId { get; set; }
    public List<SavedLocationProfile> SavedLocations { get; set; } = [];
    public int? CityStreetId { get; set; }
    public string? CityStreetName { get; set; }
    public int? CityHouseId { get; set; }
    public string? CityHouseName { get; set; }
    public string? CityResolvedQueue { get; set; }
    public string? PreferredMonitorId { get; set; }
    public string? PreferredMonitorName { get; set; }
    public double? TaskbarOffsetX { get; set; }
    public double? TaskbarOffsetY { get; set; }
    public Dictionary<string, double> MonitorOffsetsX { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, double> MonitorOffsetsY { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool ShowOnlyRemainingToday { get; set; }
    public bool EnableToastNotifications { get; set; } = true;
    public bool ShowIconOnPowerOn { get; set; } = true;
    public bool ShowIconOnOutageSoon { get; set; } = true;
    public bool ShowIconOnPowerOff { get; set; } = true;
}

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsFilePath;
    private readonly string _defaultSubQueue;

    public AppSettings Current { get; private set; }

    public string SettingsFilePath => _settingsFilePath;

    public SettingsService(string settingsFilePath, string defaultSubQueue = "5.1")
    {
        _settingsFilePath = settingsFilePath;
        _defaultSubQueue = SubQueueId.IsValid(defaultSubQueue) ? SubQueueId.Normalize(defaultSubQueue) : "5.1";
        Current = new AppSettings { SubQueue = _defaultSubQueue };
    }

    private sealed class LegacyCherkasySettings
    {
        public string? SubQueue { get; set; }
        public string? PreferredMonitorId { get; set; }
        public string? PreferredMonitorName { get; set; }
        public double? TaskbarOffsetX { get; set; }
        public double? TaskbarOffsetY { get; set; }
        public Dictionary<string, double>? MonitorOffsetsX { get; set; }
        public Dictionary<string, double>? MonitorOffsetsY { get; set; }
        public bool ShowOnlyRemainingToday { get; set; }
        public bool ShowIconOnPowerOn { get; set; } = true;
        public bool ShowIconOnOutageSoon { get; set; } = true;
        public bool ShowIconOnPowerOff { get; set; } = true;
    }

    public AppSettings Load(bool allowLegacyV1Migration = false)
    {
        try
        {
            if (allowLegacyV1Migration && !File.Exists(_settingsFilePath))
            {
                var migratedFromV1 = TryMigrateFromLegacyV1AppData();
                if (migratedFromV1 is not null)
                {
                    Current = migratedFromV1;
                    Save();
                    return Current;
                }
            }

            if (File.Exists(_settingsFilePath))
            {
                string json = File.ReadAllText(_settingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.SubQueue = SubQueueId.IsValid(loaded.SubQueue)
                        ? SubQueueId.Normalize(loaded.SubQueue)
                        : _defaultSubQueue;
                    loaded.SavedLocations = (loaded.SavedLocations ?? [])
                        .Where(l => l is not null && SubQueueId.IsValid(l.SubQueue))
                        .ToList();
                    loaded.MonitorOffsetsX = loaded.MonitorOffsetsX is not null
                        ? new Dictionary<string, double>(loaded.MonitorOffsetsX, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                    loaded.MonitorOffsetsY = loaded.MonitorOffsetsY is not null
                        ? new Dictionary<string, double>(loaded.MonitorOffsetsY, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

                    string? activeId = loaded.ActiveLocationId;
                    var migrated = SavedLocationBook.TryMigrateLegacyCityAddress(
                        loaded.SavedLocations,
                        loaded.ProviderMode,
                        loaded.CityStreetId,
                        loaded.CityStreetName,
                        loaded.CityHouseId,
                        loaded.CityHouseName,
                        loaded.CityResolvedQueue,
                        ref activeId);

                    bool normalizedPrimary = false;
                    if (loaded.SavedLocations.Count > 0 && !loaded.SavedLocations.Any(x => x.IsPrimary))
                    {
                        SavedLocationBook.EnsurePrimaryLocation(
                            loaded.SavedLocations,
                            loaded.ProviderMode,
                            loaded.SubQueue,
                            loaded.CityStreetId,
                            loaded.CityStreetName,
                            loaded.CityHouseId,
                            loaded.CityHouseName,
                            loaded.CityResolvedQueue,
                            ref activeId);
                        normalizedPrimary = true;
                    }

                    loaded.ActiveLocationId = activeId;

                    var activeLoc = loaded.SavedLocations.FirstOrDefault(
                        x => string.Equals(x.Id, loaded.ActiveLocationId, StringComparison.OrdinalIgnoreCase));
                    if (activeLoc is not null)
                    {
                        loaded.ProviderMode = activeLoc.ProviderId;
                        loaded.SubQueue = activeLoc.SubQueue;
                    }

                    Current = loaded;
                    if (migrated is not null || normalizedPrimary)
                    {
                        Save();
                    }
                    return Current;
                }
            }
        }
        catch
        {
            // Fall back to defaults on corrupted file
        }

        Current = new AppSettings { SubQueue = _defaultSubQueue };
        Save();
        return Current;
    }

    private AppSettings? TryMigrateFromLegacyV1AppData()
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string legacyKyivPath = Path.Combine(appData, "KyivElectroWidget", "kyiv", "settings.json");
            string legacyCherkasyPath = Path.Combine(appData, "CherkasyElectroWidget", "settings.json");

            AppSettings? kyivSettings = null;
            if (File.Exists(legacyKyivPath))
            {
                kyivSettings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(legacyKyivPath), JsonOptions);
            }

            LegacyCherkasySettings? cherkasySettings = null;
            if (File.Exists(legacyCherkasyPath))
            {
                cherkasySettings = JsonSerializer.Deserialize<LegacyCherkasySettings>(File.ReadAllText(legacyCherkasyPath), JsonOptions);
            }

            if (kyivSettings is not null)
            {
                kyivSettings.SubQueue = SubQueueId.IsValid(kyivSettings.SubQueue)
                    ? SubQueueId.Normalize(kyivSettings.SubQueue)
                    : _defaultSubQueue;
                kyivSettings.SavedLocations = (kyivSettings.SavedLocations ?? [])
                    .Where(l => l is not null && SubQueueId.IsValid(l.SubQueue))
                    .ToList();
                kyivSettings.MonitorOffsetsX = kyivSettings.MonitorOffsetsX is not null
                    ? new Dictionary<string, double>(kyivSettings.MonitorOffsetsX, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                kyivSettings.MonitorOffsetsY = kyivSettings.MonitorOffsetsY is not null
                    ? new Dictionary<string, double>(kyivSettings.MonitorOffsetsY, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

                string? activeId = kyivSettings.ActiveLocationId;
                SavedLocationBook.TryMigrateLegacyCityAddress(
                    kyivSettings.SavedLocations,
                    kyivSettings.ProviderMode,
                    kyivSettings.CityStreetId,
                    kyivSettings.CityStreetName,
                    kyivSettings.CityHouseId,
                    kyivSettings.CityHouseName,
                    kyivSettings.CityResolvedQueue,
                    ref activeId);

                if (cherkasySettings is not null && SubQueueId.IsValidStandard(cherkasySettings.SubQueue))
                {
                    SavedLocationBook.EnsurePrimaryLocation(
                        kyivSettings.SavedLocations,
                        kyivSettings.ProviderMode,
                        kyivSettings.SubQueue,
                        kyivSettings.CityStreetId,
                        kyivSettings.CityStreetName,
                        kyivSettings.CityHouseId,
                        kyivSettings.CityHouseName,
                        kyivSettings.CityResolvedQueue,
                        ref activeId);

                    if (!kyivSettings.SavedLocations.Any(x => x.IsCherkasy))
                    {
                        SavedLocationBook.Upsert(
                            kyivSettings.SavedLocations,
                            new SavedLocationProfile(
                                Id: string.Empty,
                                CustomLabel: "Черкаси",
                                ProviderId: "cherkasy",
                                SubQueue: SubQueueId.Normalize(cherkasySettings.SubQueue!),
                                IsPrimary: false));
                    }
                }
                else if (kyivSettings.SavedLocations.Count > 0 && !kyivSettings.SavedLocations.Any(x => x.IsPrimary))
                {
                    SavedLocationBook.EnsurePrimaryLocation(
                        kyivSettings.SavedLocations,
                        kyivSettings.ProviderMode,
                        kyivSettings.SubQueue,
                        kyivSettings.CityStreetId,
                        kyivSettings.CityStreetName,
                        kyivSettings.CityHouseId,
                        kyivSettings.CityHouseName,
                        kyivSettings.CityResolvedQueue,
                        ref activeId);
                }

                kyivSettings.ActiveLocationId = activeId;
                var activeLoc = kyivSettings.SavedLocations.FirstOrDefault(
                    x => string.Equals(x.Id, kyivSettings.ActiveLocationId, StringComparison.OrdinalIgnoreCase));
                if (activeLoc is not null)
                {
                    kyivSettings.ProviderMode = activeLoc.ProviderId;
                    kyivSettings.SubQueue = activeLoc.SubQueue;
                }

                return kyivSettings;
            }

            if (cherkasySettings is not null)
            {
                string cherkasyQueue = SubQueueId.IsValidStandard(cherkasySettings.SubQueue)
                    ? SubQueueId.Normalize(cherkasySettings.SubQueue!)
                    : "1.1";

                var migrated = new AppSettings
                {
                    ProviderMode = "cherkasy",
                    SubQueue = cherkasyQueue,
                    PreferredMonitorId = cherkasySettings.PreferredMonitorId,
                    PreferredMonitorName = cherkasySettings.PreferredMonitorName,
                    TaskbarOffsetX = cherkasySettings.TaskbarOffsetX,
                    TaskbarOffsetY = cherkasySettings.TaskbarOffsetY,
                    MonitorOffsetsX = cherkasySettings.MonitorOffsetsX is not null
                        ? new Dictionary<string, double>(cherkasySettings.MonitorOffsetsX, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase),
                    MonitorOffsetsY = cherkasySettings.MonitorOffsetsY is not null
                        ? new Dictionary<string, double>(cherkasySettings.MonitorOffsetsY, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase),
                    ShowOnlyRemainingToday = cherkasySettings.ShowOnlyRemainingToday,
                    ShowIconOnPowerOn = cherkasySettings.ShowIconOnPowerOn,
                    ShowIconOnOutageSoon = cherkasySettings.ShowIconOnOutageSoon,
                    ShowIconOnPowerOff = cherkasySettings.ShowIconOnPowerOff
                };

                string? activeId = null;
                SavedLocationBook.EnsurePrimaryLocation(
                    migrated.SavedLocations,
                    migrated.ProviderMode,
                    migrated.SubQueue,
                    null, null, null, null, null,
                    ref activeId);
                migrated.ActiveLocationId = activeId;
                return migrated;
            }
        }
        catch
        {
            // Ignore migration IO errors
        }

        return null;
    }

    public SavedLocationProfile? GetActiveLocation()
    {
        if (string.IsNullOrWhiteSpace(Current.ActiveLocationId))
            return null;

        return Current.SavedLocations.FirstOrDefault(
            x => string.Equals(x.Id, Current.ActiveLocationId, StringComparison.OrdinalIgnoreCase));
    }

    public SavedLocationProfile? GetPrimaryLocation() =>
        Current.SavedLocations.FirstOrDefault(x => x.IsPrimary);

    public SavedLocationProfile EnsurePrimaryLocationInitialized()
    {
        string? activeId = Current.ActiveLocationId;
        var primary = SavedLocationBook.EnsurePrimaryLocation(
            Current.SavedLocations,
            Current.ProviderMode,
            Current.SubQueue,
            Current.CityStreetId,
            Current.CityStreetName,
            Current.CityHouseId,
            Current.CityHouseName,
            Current.CityResolvedQueue,
            ref activeId);

        Current.ActiveLocationId = activeId;
        if (GetActiveLocation() is { } activeLoc)
        {
            Current.ProviderMode = activeLoc.ProviderId;
            Current.SubQueue = activeLoc.SubQueue;
            SyncLegacyCityFields(activeLoc);
        }

        Save();
        return primary;
    }

    public bool SetPrimaryLocation(string locationId, bool alsoActivate = true)
    {
        if (!SavedLocationBook.SetPrimary(Current.SavedLocations, locationId))
            return false;

        if (alsoActivate && GetPrimaryLocation() is { } primary)
        {
            ActivateLocationInternal(primary);
        }

        Save();
        return true;
    }

    public SavedLocationProfile AddOrUpdateLocation(SavedLocationProfile location, bool setActive = false)
    {
        var saved = SavedLocationBook.Upsert(Current.SavedLocations, location);
        bool isAlreadyActive = !string.IsNullOrWhiteSpace(Current.ActiveLocationId) &&
                               string.Equals(saved.Id, Current.ActiveLocationId, StringComparison.OrdinalIgnoreCase);

        if (setActive || isAlreadyActive || GetActiveLocation() is null)
        {
            ActivateLocationInternal(saved);
        }
        Save();
        return saved;
    }

    public bool ActivateLocation(string locationId)
    {
        var found = Current.SavedLocations.FirstOrDefault(
            x => string.Equals(x.Id, locationId, StringComparison.OrdinalIgnoreCase));
        if (found is null)
            return false;

        ActivateLocationInternal(found);
        Save();
        return true;
    }

    public bool RemoveLocation(string locationId)
    {
        var result = SavedLocationBook.Remove(
            Current.SavedLocations,
            Current.ActiveLocationId,
            Current.ProviderMode,
            Current.SubQueue,
            locationId,
            _defaultSubQueue);

        if (!result.Removed)
            return false;

        Current.ActiveLocationId = result.NewActiveLocationId;
        Current.ProviderMode = result.NewProviderMode;
        Current.SubQueue = result.NewSubQueue;

        if (GetActiveLocation() is { } activeLoc)
        {
            SyncLegacyCityFields(activeLoc);
        }

        Save();
        return true;
    }

    private void ActivateLocationInternal(SavedLocationProfile loc)
    {
        Current.ActiveLocationId = loc.Id;
        Current.ProviderMode = loc.ProviderId;
        Current.SubQueue = loc.SubQueue;
        SyncLegacyCityFields(loc);
    }

    private void SyncLegacyCityFields(SavedLocationProfile loc)
    {
        if (loc.IsCityAddress)
        {
            Current.CityStreetId = loc.StreetId;
            Current.CityStreetName = loc.StreetName;
            Current.CityHouseId = loc.HouseId;
            Current.CityHouseName = loc.HouseName;
            Current.CityResolvedQueue = loc.SubQueue;
        }
    }

    public SavedKyivAddress? GetSavedCityAddress()
    {
        if (GetActiveLocation() is { IsCityAddress: true } activeCity &&
            activeCity.StreetId is > 0 &&
            activeCity.HouseId is > 0)
        {
            return new SavedKyivAddress(
                activeCity.StreetId.Value,
                activeCity.StreetName!,
                activeCity.HouseId.Value,
                activeCity.HouseName!,
                activeCity.SubQueue);
        }

        if (Current.CityStreetId is > 0 &&
            Current.CityHouseId is > 0 &&
            !string.IsNullOrWhiteSpace(Current.CityStreetName) &&
            !string.IsNullOrWhiteSpace(Current.CityHouseName) &&
            SubQueueId.IsValid(Current.CityResolvedQueue))
        {
            return new SavedKyivAddress(
                Current.CityStreetId.Value,
                Current.CityStreetName.Trim(),
                Current.CityHouseId.Value,
                Current.CityHouseName.Trim(),
                SubQueueId.Normalize(Current.CityResolvedQueue!));
        }

        return null;
    }

    public void SetKyivCityAddress(SavedKyivAddress address)
    {
        var profile = new SavedLocationProfile(
            Id: string.Empty,
            CustomLabel: null,
            ProviderId: "kyiv-city",
            SubQueue: address.ResolvedQueue,
            StreetId: address.StreetId,
            StreetName: address.StreetName,
            HouseId: address.HouseId,
            HouseName: address.HouseName);

        AddOrUpdateLocation(profile, setActive: true);
    }

    public void SetPrimaryStandardQueue(string providerId, string subQueue)
    {
        string normProvider = RegionCatalog.NormalizeProviderId(providerId);
        if (!RegionCatalog.IsValidQueueForRegion(normProvider, subQueue))
            return;

        string normalized = SubQueueId.Normalize(subQueue);

        if (Current.SavedLocations.Count == 0)
        {
            Current.ActiveLocationId = null;
            Current.ProviderMode = normProvider;
            Current.SubQueue = normalized;
            Save();
            return;
        }

        var primary = GetPrimaryLocation() ?? EnsurePrimaryLocationInitialized();
        var updatedPrimary = SavedLocationBook.Upsert(
            Current.SavedLocations,
            new SavedLocationProfile(
                Id: primary.Id,
                CustomLabel: primary.CustomLabel,
                ProviderId: normProvider,
                SubQueue: normalized,
                IsPrimary: true));

        ActivateLocationInternal(updatedPrimary);
        Save();
    }

    public void SetKyivRegionGroup(string subQueue) => SetPrimaryStandardQueue("kyiv", subQueue);

    public void SetCherkasyQueue(string subQueue) => SetPrimaryStandardQueue("cherkasy", subQueue);

    public double? GetOffsetX(string monitorId, bool isPrimary)
    {
        if (!string.IsNullOrWhiteSpace(monitorId) && Current.MonitorOffsetsX.TryGetValue(monitorId, out double val))
            return val;

        return isPrimary ? Current.TaskbarOffsetX : null;
    }

    public void SetOffsetX(string monitorId, bool isPrimary, double offsetDip)
    {
        if (!string.IsNullOrWhiteSpace(monitorId))
        {
            Current.MonitorOffsetsX[monitorId] = offsetDip;
        }
        if (isPrimary)
        {
            Current.TaskbarOffsetX = offsetDip;
        }
        Save();
    }

    public double? GetOffsetY(string monitorId, bool isPrimary)
    {
        if (!string.IsNullOrWhiteSpace(monitorId) && Current.MonitorOffsetsY.TryGetValue(monitorId, out double val))
            return val;

        return isPrimary ? Current.TaskbarOffsetY : null;
    }

    public void SetOffsetY(string monitorId, bool isPrimary, double offsetDip)
    {
        if (!string.IsNullOrWhiteSpace(monitorId))
        {
            Current.MonitorOffsetsY[monitorId] = offsetDip;
        }
        if (isPrimary)
        {
            Current.TaskbarOffsetY = offsetDip;
        }
        Save();
    }

    public void ResetOffsetForMonitor(string monitorId, bool isPrimary)
    {
        if (!string.IsNullOrWhiteSpace(monitorId))
        {
            Current.MonitorOffsetsX.Remove(monitorId);
            Current.MonitorOffsetsY.Remove(monitorId);
        }
        if (isPrimary)
        {
            Current.TaskbarOffsetX = null;
            Current.TaskbarOffsetY = null;
        }
        Save();
    }

    public void SetPreferredMonitor(string? monitorId, string? friendlyName)
    {
        Current.PreferredMonitorId = string.IsNullOrWhiteSpace(monitorId) ? null : monitorId.Trim();
        Current.PreferredMonitorName = string.IsNullOrWhiteSpace(friendlyName) ? null : friendlyName.Trim();
        Save();
    }

    public void SetIconVisibility(bool showOnPowerOn, bool showOnOutageSoon, bool showOnPowerOff)
    {
        Current.ShowIconOnPowerOn = showOnPowerOn;
        Current.ShowIconOnOutageSoon = showOnOutageSoon;
        Current.ShowIconOnPowerOff = showOnPowerOff;
        Save();
    }

    public void Save()
    {
        try
        {
            string? directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(_settingsFilePath, json);
        }
        catch
        {
            // Ignore transient IO failures
        }
    }
}
