using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Services;

public static class ScheduleEvaluator
{
    public static readonly TimeSpan OutageWarningThreshold = TimeSpan.FromMinutes(30);

    public static PowerStatusSnapshot Evaluate(
        DateTimeOffset nowLocal,
        string subQueue,
        IReadOnlyDictionary<DateOnly, DailySchedule> schedulesByDate)
    {
        DateOnly todayDate = DateOnly.FromDateTime(nowLocal.DateTime);
        DateOnly tomorrowDate = todayDate.AddDays(1);

        schedulesByDate.TryGetValue(todayDate, out var todaySchedule);
        schedulesByDate.TryGetValue(tomorrowDate, out var tomorrowSchedule);

        return Evaluate(nowLocal, subQueue, todaySchedule, tomorrowSchedule);
    }

    public static PowerStatusSnapshot Evaluate(
        DateTimeOffset nowLocal,
        string subQueue,
        DailySchedule? todaySchedule,
        DailySchedule? tomorrowSchedule)
    {
        TimeSpan nowTime = nowLocal.TimeOfDay;
        DateTimeOffset todayMidnight = new(nowLocal.Date, nowLocal.Offset);
        DateTimeOffset tomorrowMidnight = todayMidnight.AddDays(1);

        var todayViews = BuildIntervalViews(todaySchedule?.GetIntervalsForQueue(subQueue) ?? [], nowTime, isToday: true);
        var tomorrowViews = BuildIntervalViews(tomorrowSchedule?.GetIntervalsForQueue(subQueue) ?? [], nowTime, isToday: false);

        if (todaySchedule is null)
        {
            string noDataSubtitle = tomorrowSchedule is not null
                ? "є графік на завтра"
                : "графік не завантажено";

            return new PowerStatusSnapshot(
                SubQueue: subQueue,
                IndicatorState: PowerIndicatorState.NoData,
                Headline: "Немає даних",
                Subtitle: noDataSubtitle,
                EvaluatedAt: nowLocal,
                NextChangeAt: null,
                TimeUntilChange: null,
                TodaySchedule: null,
                TomorrowSchedule: tomorrowSchedule,
                TodayIntervals: todayViews,
                TomorrowIntervals: tomorrowViews);
        }

        if (todaySchedule.IsEmergencyShutdown)
        {
            return new PowerStatusSnapshot(
                SubQueue: subQueue,
                IndicatorState: PowerIndicatorState.PowerOff,
                Headline: "Екстрені відкл.",
                Subtitle: "графіки не діють",
                EvaluatedAt: nowLocal,
                NextChangeAt: null,
                TimeUntilChange: null,
                TodaySchedule: todaySchedule,
                TomorrowSchedule: tomorrowSchedule,
                TodayIntervals: todayViews,
                TomorrowIntervals: tomorrowViews);
        }

        var mergedToday = TimeInterval.MergeAdjacentOrOverlapping(todaySchedule.GetIntervalsForQueue(subQueue));
        var mergedTomorrow = tomorrowSchedule is not null
            ? TimeInterval.MergeAdjacentOrOverlapping(tomorrowSchedule.GetIntervalsForQueue(subQueue))
            : [];

        foreach (var interval in mergedToday)
        {
            if (interval.Contains(nowTime))
            {
                DateTimeOffset outageEndsAt = todayMidnight + interval.End;
                string endLabel = interval.EndFormatted;

                if (interval.End == TimeInterval.EndOfDay &&
                    mergedTomorrow.Count > 0 &&
                    mergedTomorrow[0].Start == TimeSpan.Zero)
                {
                    outageEndsAt = tomorrowMidnight + mergedTomorrow[0].End;
                    endLabel = mergedTomorrow[0].EndFormatted;
                }

                TimeSpan remaining = outageEndsAt - nowLocal;
                return new PowerStatusSnapshot(
                    SubQueue: subQueue,
                    IndicatorState: PowerIndicatorState.PowerOff,
                    Headline: "Немає світла",
                    Subtitle: $"до {endLabel} ({FormatDuration(remaining)})",
                    EvaluatedAt: nowLocal,
                    NextChangeAt: outageEndsAt,
                    TimeUntilChange: remaining,
                    TodaySchedule: todaySchedule,
                    TomorrowSchedule: tomorrowSchedule,
                    TodayIntervals: todayViews,
                    TomorrowIntervals: tomorrowViews);
            }
        }

        foreach (var interval in mergedToday)
        {
            if (interval.Start > nowTime)
            {
                DateTimeOffset outageStartsAt = todayMidnight + interval.Start;
                TimeSpan untilOutage = outageStartsAt - nowLocal;
                var state = untilOutage <= OutageWarningThreshold
                    ? PowerIndicatorState.OutageSoon
                    : PowerIndicatorState.PowerOn;

                return new PowerStatusSnapshot(
                    SubQueue: subQueue,
                    IndicatorState: state,
                    Headline: "Світло є",
                    Subtitle: $"до {interval.StartFormatted} ({FormatDuration(untilOutage)})",
                    EvaluatedAt: nowLocal,
                    NextChangeAt: outageStartsAt,
                    TimeUntilChange: untilOutage,
                    TodaySchedule: todaySchedule,
                    TomorrowSchedule: tomorrowSchedule,
                    TodayIntervals: todayViews,
                    TomorrowIntervals: tomorrowViews);
            }
        }

        if (mergedTomorrow.Count > 0)
        {
            DateTimeOffset tomorrowFirstStart = tomorrowMidnight + mergedTomorrow[0].Start;
            TimeSpan untilTomorrowOutage = tomorrowFirstStart - nowLocal;
            if (untilTomorrowOutage <= OutageWarningThreshold && untilTomorrowOutage > TimeSpan.Zero)
            {
                return new PowerStatusSnapshot(
                    SubQueue: subQueue,
                    IndicatorState: PowerIndicatorState.OutageSoon,
                    Headline: "Світло є",
                    Subtitle: $"до {mergedTomorrow[0].StartFormatted} ({FormatDuration(untilTomorrowOutage)})",
                    EvaluatedAt: nowLocal,
                    NextChangeAt: tomorrowFirstStart,
                    TimeUntilChange: untilTomorrowOutage,
                    TodaySchedule: todaySchedule,
                    TomorrowSchedule: tomorrowSchedule,
                    TodayIntervals: todayViews,
                    TomorrowIntervals: tomorrowViews);
            }
        }

        return new PowerStatusSnapshot(
            SubQueue: subQueue,
            IndicatorState: PowerIndicatorState.PowerOn,
            Headline: "Світло є",
            Subtitle: "до кінця доби",
            EvaluatedAt: nowLocal,
            NextChangeAt: null,
            TimeUntilChange: null,
            TodaySchedule: todaySchedule,
            TomorrowSchedule: tomorrowSchedule,
            TodayIntervals: todayViews,
            TomorrowIntervals: tomorrowViews);
    }

    public static string FormatDuration(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
            return "1хв";

        int totalMinutes = Math.Max(1, (int)Math.Ceiling(duration.TotalMinutes));
        int hours = totalMinutes / 60;
        int minutes = totalMinutes % 60;

        if (hours > 0 && minutes > 0)
            return $"{hours}г {minutes}хв";
        if (hours > 0)
            return $"{hours}г";
        return $"{minutes}хв";
    }

    private static IReadOnlyList<ScheduleIntervalView> BuildIntervalViews(
        IReadOnlyList<TimeInterval> intervals,
        TimeSpan nowTime,
        bool isToday)
    {
        if (intervals.Count == 0)
            return [];

        var views = new List<ScheduleIntervalView>(intervals.Count);
        foreach (var interval in intervals)
        {
            IntervalProgressState progress = !isToday
                ? IntervalProgressState.Future
                : interval.Contains(nowTime)
                    ? IntervalProgressState.Current
                    : interval.IsPast(nowTime)
                        ? IntervalProgressState.Past
                        : IntervalProgressState.Future;

            views.Add(new ScheduleIntervalView(interval, progress));
        }

        return views;
    }
}
