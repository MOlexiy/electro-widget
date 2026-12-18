using System.IO;
using System.Text.Json;
using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.App.Services;

public sealed class AppSettings
{
    public string ProviderMode { get; set; } = "kyiv";
    public string SubQueue { get; set; } = "5.1";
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

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                string json = File.ReadAllText(_settingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.SubQueue = SubQueueId.IsValid(loaded.SubQueue)
                        ? SubQueueId.Normalize(loaded.SubQueue)
                        : _defaultSubQueue;
                    loaded.MonitorOffsetsX = loaded.MonitorOffsetsX is not null
                        ? new Dictionary<string, double>(loaded.MonitorOffsetsX, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                    loaded.MonitorOffsetsY = loaded.MonitorOffsetsY is not null
                        ? new Dictionary<string, double>(loaded.MonitorOffsetsY, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

                    Current = loaded;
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

    public SavedKyivAddress? GetSavedCityAddress()
    {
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
        Current.ProviderMode = "kyiv-city";
        Current.CityStreetId = address.StreetId;
        Current.CityStreetName = address.StreetName.Trim();
        Current.CityHouseId = address.HouseId;
        Current.CityHouseName = address.HouseName.Trim();
        Current.CityResolvedQueue = SubQueueId.Normalize(address.ResolvedQueue);
        Current.SubQueue = Current.CityResolvedQueue;
        Save();
    }

    public void SetKyivRegionGroup(string subQueue)
    {
        Current.ProviderMode = "kyiv";
        Current.SubQueue = SubQueueId.Normalize(subQueue);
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
