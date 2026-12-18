namespace KyivElectroWidget.Core.Models;

public enum ScheduleChangeSeverity
{
    Unchanged = 0,
    Improved = 1,   // Less outage time (more power!) -> Green banner
    Worsened = 2,   // More outage time (less power!) -> Red/Orange banner
    Shifted = 3     // Same total minutes, but outage hours shifted -> Amber banner
}

public sealed record ScheduleDiffResult(
    DateOnly TargetDate,
    string SubQueue,
    int OldTotalOutageMinutes,
    int NewTotalOutageMinutes,
    int DeltaOutageMinutes,
    IReadOnlyList<TimeInterval> AddedOutageIntervals,
    IReadOnlyList<TimeInterval> CancelledOutageIntervals,
    ScheduleChangeSeverity Severity,
    DateTimeOffset DetectedAt)
{
    public bool HasChanges => Severity != ScheduleChangeSeverity.Unchanged;

    public string FormatHeadline()
    {
        return Severity switch
        {
            ScheduleChangeSeverity.Improved =>
                $"Світла стало більше (+{FormatMinutes(Math.Abs(DeltaOutageMinutes))})",
            ScheduleChangeSeverity.Worsened =>
                $"Додано відключення (+{FormatMinutes(DeltaOutageMinutes)} без світла)",
            ScheduleChangeSeverity.Shifted =>
                "Графік зміщено (загальний час без змін)",
            _ => "Графік без змін"
        };
    }

    public string FormatDetails()
    {
        var lines = new List<string>(2);
        if (CancelledOutageIntervals.Count > 0)
        {
            lines.Add($"Скасовано: {string.Join(", ", CancelledOutageIntervals)}");
        }
        if (AddedOutageIntervals.Count > 0)
        {
            lines.Add($"Додано: {string.Join(", ", AddedOutageIntervals)}");
        }
        return string.Join("\n", lines);
    }

    public static string FormatMinutes(int totalMinutes)
    {
        int abs = Math.Abs(totalMinutes);
        int h = abs / 60;
        int m = abs % 60;
        if (h > 0 && m > 0)
            return $"{h}г {m}хв";
        if (h > 0)
            return $"{h}г";
        return $"{m}хв";
    }
}
