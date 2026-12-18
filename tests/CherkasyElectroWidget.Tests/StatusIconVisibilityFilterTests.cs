using CherkasyElectroWidget.Core.Models;
using CherkasyElectroWidget.Core.Services;

namespace CherkasyElectroWidget.Tests;

public sealed class StatusIconVisibilityFilterTests
{
    [Fact]
    public void ShouldShowIcon_GreenHiddenYellowAndRedEnabled_HidesOnlyPowerOn()
    {
        Assert.False(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.PowerOn, false, true, true));
        Assert.True(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.OutageSoon, false, true, true));
        Assert.True(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.PowerOff, false, true, true));
        Assert.True(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.NoData, false, true, true));
    }

    [Fact]
    public void ShouldShowIcon_AllDisabled_HidesEveryStateIncludingNoData()
    {
        Assert.False(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.PowerOn, false, false, false));
        Assert.False(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.OutageSoon, false, false, false));
        Assert.False(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.PowerOff, false, false, false));
        Assert.False(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.NoData, false, false, false));
    }

    [Fact]
    public void ShouldShowIcon_AllEnabled_ShowsEveryState()
    {
        Assert.True(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.PowerOn, true, true, true));
        Assert.True(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.OutageSoon, true, true, true));
        Assert.True(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.PowerOff, true, true, true));
        Assert.True(StatusIconVisibilityFilter.ShouldShowIcon(PowerIndicatorState.NoData, true, true, true));
    }
}
