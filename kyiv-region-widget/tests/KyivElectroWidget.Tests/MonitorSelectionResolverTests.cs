using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.Tests;

public sealed class MonitorSelectionResolverTests
{
    private static readonly DisplayMonitorDescriptor PrimaryMonitor = new(
        PersistentId: @"\\?\DISPLAY#AUS271C#5&215be956&0&UID4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}",
        DeviceName: @"\\.\DISPLAY2",
        FriendlyName: "XG27ACMS",
        IsPrimary: true,
        WidthPx: 2560,
        HeightPx: 1440);

    private static readonly DisplayMonitorDescriptor SecondaryMonitor = new(
        PersistentId: @"\\?\DISPLAY#SAM7177#5&215be956&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}",
        DeviceName: @"\\.\DISPLAY1",
        FriendlyName: "LS28AG700N",
        IsPrimary: false,
        WidthPx: 3840,
        HeightPx: 2160);

    [Fact]
    public void Resolve_AutoModeNullPreference_SelectsPrimaryWithoutFallback()
    {
        var result = MonitorSelectionResolver.Resolve([SecondaryMonitor, PrimaryMonitor], preferredMonitorId: null);

        Assert.NotNull(result);
        Assert.Equal(PrimaryMonitor.PersistentId, result.Monitor.PersistentId);
        Assert.False(result.IsFallback);
    }

    [Fact]
    public void Resolve_SelectedSecondaryPresent_SelectsSecondaryWithoutFallback()
    {
        var result = MonitorSelectionResolver.Resolve(
            [PrimaryMonitor, SecondaryMonitor],
            preferredMonitorId: SecondaryMonitor.PersistentId);

        Assert.NotNull(result);
        Assert.Equal(SecondaryMonitor.PersistentId, result.Monitor.PersistentId);
        Assert.False(result.IsFallback);
    }

    [Fact]
    public void Resolve_SelectedMonitorDisconnectsAndReconnectsWithNewDisplayName_FallsBackAndRestores()
    {
        string preferredId = SecondaryMonitor.PersistentId;

        // 1. Secondary monitor powers off -> only Primary remains -> fallback to Primary
        var fallbackResult = MonitorSelectionResolver.Resolve([PrimaryMonitor], preferredId);
        Assert.NotNull(fallbackResult);
        Assert.Equal(PrimaryMonitor.PersistentId, fallbackResult.Monitor.PersistentId);
        Assert.True(fallbackResult.IsFallback);

        // 2. Secondary monitor powers back on, Windows assigns a different \\.\DISPLAY3 name
        var reconnectedSecondary = SecondaryMonitor with { DeviceName = @"\\.\DISPLAY3" };
        var restoredResult = MonitorSelectionResolver.Resolve([PrimaryMonitor, reconnectedSecondary], preferredId);
        Assert.NotNull(restoredResult);
        Assert.Equal(reconnectedSecondary.PersistentId, restoredResult.Monitor.PersistentId);
        Assert.Equal(@"\\.\DISPLAY3", restoredResult.Monitor.DeviceName);
        Assert.False(restoredResult.IsFallback);
    }
}
