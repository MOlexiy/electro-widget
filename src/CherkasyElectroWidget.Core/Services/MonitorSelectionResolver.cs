using CherkasyElectroWidget.Core.Models;

namespace CherkasyElectroWidget.Core.Services;

public static class MonitorSelectionResolver
{
    public static MonitorResolutionResult? Resolve(
        IReadOnlyList<DisplayMonitorDescriptor> activeMonitors,
        string? preferredMonitorId)
    {
        if (activeMonitors.Count == 0)
            return null;

        var primary = activeMonitors.FirstOrDefault(m => m.IsPrimary) ?? activeMonitors[0];

        if (string.IsNullOrWhiteSpace(preferredMonitorId))
            return new MonitorResolutionResult(primary, IsFallback: false);

        string targetId = preferredMonitorId.Trim();

        var exactByPersistent = activeMonitors.FirstOrDefault(
            m => string.Equals(m.PersistentId, targetId, StringComparison.OrdinalIgnoreCase));
        if (exactByPersistent is not null)
            return new MonitorResolutionResult(exactByPersistent, IsFallback: false);

        var exactByDevice = activeMonitors.FirstOrDefault(
            m => string.Equals(m.DeviceName, targetId, StringComparison.OrdinalIgnoreCase));
        if (exactByDevice is not null)
            return new MonitorResolutionResult(exactByDevice, IsFallback: false);

        return new MonitorResolutionResult(primary, IsFallback: true);
    }
}
