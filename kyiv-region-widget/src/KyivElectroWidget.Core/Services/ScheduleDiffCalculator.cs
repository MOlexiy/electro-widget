using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Services;

public static class ScheduleDiffCalculator
{
    public static ScheduleDiffResult Calculate(
        DateOnly targetDate,
        string subQueue,
        IEnumerable<TimeInterval> previousIntervals,
        IEnumerable<TimeInterval> currentIntervals,
        DateTimeOffset? detectedAt = null)
    {
        var mergedOld = TimeInterval.MergeAdjacentOrOverlapping(previousIntervals);
        var mergedNew = TimeInterval.MergeAdjacentOrOverlapping(currentIntervals);

        int oldMinutes = mergedOld.Sum(i => i.TotalMinutes);
        int newMinutes = mergedNew.Sum(i => i.TotalMinutes);
        int deltaMinutes = newMinutes - oldMinutes;

        var addedOutages = SubtractIntervals(mergedNew, mergedOld);
        var cancelledOutages = SubtractIntervals(mergedOld, mergedNew);

        ScheduleChangeSeverity severity;
        if (addedOutages.Count == 0 && cancelledOutages.Count == 0)
        {
            severity = ScheduleChangeSeverity.Unchanged;
        }
        else if (deltaMinutes < 0)
        {
            severity = ScheduleChangeSeverity.Improved;
        }
        else if (deltaMinutes > 0)
        {
            severity = ScheduleChangeSeverity.Worsened;
        }
        else
        {
            severity = ScheduleChangeSeverity.Shifted;
        }

        return new ScheduleDiffResult(
            TargetDate: targetDate,
            SubQueue: SubQueueId.Normalize(subQueue),
            OldTotalOutageMinutes: oldMinutes,
            NewTotalOutageMinutes: newMinutes,
            DeltaOutageMinutes: deltaMinutes,
            AddedOutageIntervals: addedOutages,
            CancelledOutageIntervals: cancelledOutages,
            Severity: severity,
            DetectedAt: detectedAt ?? DateTimeOffset.Now);
    }

    public static IReadOnlyList<TimeInterval> SubtractIntervals(
        IReadOnlyList<TimeInterval> source,
        IReadOnlyList<TimeInterval> toSubtract)
    {
        if (source.Count == 0)
            return [];
        if (toSubtract.Count == 0)
            return source;

        var result = new List<TimeInterval>();

        foreach (var seg in source)
        {
            TimeSpan cursor = seg.Start;

            foreach (var rem in toSubtract)
            {
                if (rem.End <= cursor)
                    continue;

                if (rem.Start >= seg.End)
                    break;

                if (rem.Start > cursor)
                {
                    result.Add(new TimeInterval(cursor, rem.Start));
                }

                if (rem.End > cursor)
                {
                    cursor = rem.End;
                }

                if (cursor >= seg.End)
                    break;
            }

            if (cursor < seg.End)
            {
                result.Add(new TimeInterval(cursor, seg.End));
            }
        }

        return result;
    }
}
