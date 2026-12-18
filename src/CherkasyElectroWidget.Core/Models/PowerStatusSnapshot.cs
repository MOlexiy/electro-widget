namespace CherkasyElectroWidget.Core.Models;

public enum PowerIndicatorState
{
    NoData = 0,
    PowerOn = 1,
    OutageSoon = 2,
    PowerOff = 3
}

public enum IntervalProgressState
{
    Past = 0,
    Current = 1,
    Future = 2
}

public sealed record ScheduleIntervalView(
    TimeInterval Interval,
    IntervalProgressState ProgressState);

public sealed record PowerStatusSnapshot(
    string SubQueue,
    PowerIndicatorState IndicatorState,
    string Headline,
    string Subtitle,
    DateTimeOffset EvaluatedAt,
    DateTimeOffset? NextChangeAt,
    TimeSpan? TimeUntilChange,
    DailySchedule? TodaySchedule,
    DailySchedule? TomorrowSchedule,
    IReadOnlyList<ScheduleIntervalView> TodayIntervals,
    IReadOnlyList<ScheduleIntervalView> TomorrowIntervals);
