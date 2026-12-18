using System.IO;
using System.Text.Json;
using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.App.Services;

public sealed class AppSettings
{
    public string SubQueue { get; set; } = "5.1";
    public double? TaskbarOffsetX { get; set; }
    public double? TaskbarOffsetY { get; set; }
    public bool ShowOnlyRemainingToday { get; set; }
    public bool EnableToastNotifications { get; set; } = true;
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
