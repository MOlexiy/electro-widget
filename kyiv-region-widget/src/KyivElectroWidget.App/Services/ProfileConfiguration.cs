using System.IO;
using System.Text.RegularExpressions;
using KyivElectroWidget.Core.Providers;

namespace KyivElectroWidget.App.Services;

public sealed partial class ProfileConfiguration
{
    public string ProfileName { get; }
    public string ProviderId { get; }
    public double DefaultTaskbarOffsetX { get; }
    public string DataDirectory { get; }
    public string SettingsFilePath { get; }
    public string TodayCacheFilePath { get; }
    public string MutexName { get; }
    public string AutoStartRegistryValueName { get; }
    public string AutoStartLaunchArguments { get; }
    public string AppUserModelId { get; }

    [GeneratedRegex(@"[^a-zA-Z0-9_\-]")]
    private static partial Regex UnsafeCharsRegex();

    public ProfileConfiguration(string profileName, string providerId)
    {
        string sanitizedProfile = UnsafeCharsRegex().Replace(profileName.Trim().ToLowerInvariant(), "-");
        if (string.IsNullOrWhiteSpace(sanitizedProfile))
            sanitizedProfile = "kyiv";

        ProfileName = sanitizedProfile;
        ProviderId = providerId.Trim().ToLowerInvariant();

        // Position Kyiv widget at 192 DIP by default so it sits cleanly next to Cherkasy widget (at 12 DIP)
        DefaultTaskbarOffsetX = ProviderId == "cherkasy" && ProfileName == "cherkasy" ? 12.0 : 192.0;

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        DataDirectory = Path.Combine(appData, "KyivElectroWidget", ProfileName);
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
        TodayCacheFilePath = Path.Combine(DataDirectory, "today-cache.json");

        MutexName = $@"Local\KyivElectroWidget_SingleInstance_{ProfileName}";
        AutoStartRegistryValueName = $"KyivElectroWidget_{ProfileName}";
        AutoStartLaunchArguments = ProfileName == "kyiv" && ProviderId == "kyiv"
            ? string.Empty
            : ProviderId != ProfileName
                ? $"--profile {ProfileName} --provider {ProviderId}"
                : $"--profile {ProfileName}";

        AppUserModelId = $"KyivElectroWidget.Desktop.{ProfileName}";
    }

    public IScheduleProvider CreateProvider(string? overrideProviderId = null) =>
        (overrideProviderId ?? ProviderId).Trim().ToLowerInvariant() switch
        {
            "cherkasy" => new CherkasyTelegramProvider(),
            "kyiv-city" => new KyivCityScheduleProvider(),
            _ => new KyivRegionJsonProvider()
        };

    public static ProfileConfiguration ParseFromArgs(string[] args)
    {
        string profile = "kyiv";
        string? explicitProvider = null;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg.Equals("--profile", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                profile = args[++i];
            }
            else if (arg.StartsWith("--profile=", StringComparison.OrdinalIgnoreCase))
            {
                profile = arg["--profile=".Length..];
            }
            else if (arg.Equals("--provider", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                explicitProvider = args[++i];
            }
            else if (arg.StartsWith("--provider=", StringComparison.OrdinalIgnoreCase))
            {
                explicitProvider = arg["--provider=".Length..];
            }
        }

        string providerId = explicitProvider
            ?? (profile.StartsWith("cherkasy", StringComparison.OrdinalIgnoreCase)
                ? "cherkasy"
                : profile.Contains("city", StringComparison.OrdinalIgnoreCase)
                    ? "kyiv-city"
                    : "kyiv");

        return new ProfileConfiguration(profile, providerId);
    }
}
