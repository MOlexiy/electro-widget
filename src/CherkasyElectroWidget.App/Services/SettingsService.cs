using System.IO;
using System.Text.Json;
using CherkasyElectroWidget.Core.Models;

namespace CherkasyElectroWidget.App.Services;

public sealed class AppSettings
{
    public string SubQueue { get; set; } = "1.1";
    public double? TaskbarOffsetX { get; set; }
    public double? TaskbarOffsetY { get; set; }
    public bool ShowOnlyRemainingToday { get; set; }
}

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsFilePath;

    public AppSettings Current { get; private set; } = new();

    public string SettingsFilePath => _settingsFilePath;

    public SettingsService(string? customPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            _settingsFilePath = customPath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _settingsFilePath = Path.Combine(appData, "CherkasyElectroWidget", "settings.json");
        }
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
                    if (!SubQueueId.IsValid(loaded.SubQueue))
                    {
                        loaded.SubQueue = "1.1";
                    }

                    Current = loaded;
                    return Current;
                }
            }
        }
        catch
        {
            // Fall back to defaults if config file is corrupted
        }

        Current = new AppSettings();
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
