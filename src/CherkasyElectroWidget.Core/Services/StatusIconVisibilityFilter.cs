using CherkasyElectroWidget.Core.Models;

namespace CherkasyElectroWidget.Core.Services;

public static class StatusIconVisibilityFilter
{
    public static bool ShouldShowIcon(
        PowerIndicatorState state,
        bool showOnPowerOn,
        bool showOnOutageSoon,
        bool showOnPowerOff) => state switch
    {
        PowerIndicatorState.PowerOn => showOnPowerOn,
        PowerIndicatorState.OutageSoon => showOnOutageSoon,
        PowerIndicatorState.PowerOff => showOnPowerOff,
        _ => showOnPowerOn || showOnOutageSoon || showOnPowerOff
    };
}
