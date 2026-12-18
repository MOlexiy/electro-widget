namespace CherkasyElectroWidget.Core.Models;

public sealed record DisplayMonitorDescriptor(
    string PersistentId,
    string DeviceName,
    string FriendlyName,
    bool IsPrimary,
    int WidthPx,
    int HeightPx);

public sealed record MonitorResolutionResult(
    DisplayMonitorDescriptor Monitor,
    bool IsFallback);
