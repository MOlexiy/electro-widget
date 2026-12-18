using System.Diagnostics;
using Microsoft.Win32;

namespace KyivElectroWidget.App.Services;

public sealed class AutoStartService
{
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly string _registryValueName;
    private readonly string _launchArguments;

    public AutoStartService(ProfileConfiguration profile)
    {
        _registryValueName = profile.AutoStartRegistryValueName;
        _launchArguments = profile.AutoStartLaunchArguments;
    }

    public bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
            var existing = key?.GetValue(_registryValueName) as string;
            return !string.IsNullOrWhiteSpace(existing);
        }
        catch
        {
            return false;
        }
    }

    public bool SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunRegistryPath, writable: true);

            if (key is null)
                return false;

            if (enabled)
            {
                string? exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(exePath))
                    return false;

                string command = string.IsNullOrWhiteSpace(_launchArguments)
                    ? $"\"{exePath}\""
                    : $"\"{exePath}\" {_launchArguments}";

                key.SetValue(_registryValueName, command, RegistryValueKind.String);
            }
            else
            {
                if (key.GetValue(_registryValueName) is not null)
                {
                    key.DeleteValue(_registryValueName, throwOnMissingValue: false);
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
