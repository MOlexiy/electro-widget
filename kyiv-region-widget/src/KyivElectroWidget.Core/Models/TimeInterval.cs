using System.Globalization;

namespace KyivElectroWidget.Core.Models;

public readonly record struct TimeInterval : IComparable<TimeInterval>
{
    public static readonly TimeSpan EndOfDay = TimeSpan.FromHours(24);

    public TimeSpan Start { get; }
    public TimeSpan End { get; }

    public TimeInterval(TimeSpan start, TimeSpan end)
    {
        if (start < TimeSpan.Zero || start >= EndOfDay)
            throw new ArgumentOutOfRangeException(nameof(start), "Start must be within [00:00, 24:00).");
        if (end <= start || end > EndOfDay)
            throw new ArgumentOutOfRangeException(nameof(end), "End must be greater than Start and at most 24:00.");

        Start = start;
        End = end;
    }

    public TimeSpan Duration => End - Start;

    public int TotalMinutes => (int)Math.Round(Duration.TotalMinutes);

    public bool Contains(TimeSpan timeOfDay) => timeOfDay >= Start && timeOfDay < End;

    public bool IsPast(TimeSpan timeOfDay) => End <= timeOfDay;

    public bool IsFuture(TimeSpan timeOfDay) => Start > timeOfDay;

    public static string FormatTime(TimeSpan time)
    {
        if (time == EndOfDay)
            return "24:00";

        int totalHours = (int)time.TotalHours;
        return string.Create(CultureInfo.InvariantCulture, $"{totalHours:D2}:{time.Minutes:D2}");
    }

    public string StartFormatted => FormatTime(Start);
    public string EndFormatted => FormatTime(End);

    public override string ToString() => $"{StartFormatted} - {EndFormatted}";

    public int CompareTo(TimeInterval other)
    {
        int startComparison = Start.CompareTo(other.Start);
        return startComparison != 0 ? startComparison : End.CompareTo(other.End);
    }

    public static bool TryParse(string startText, string endText, out TimeInterval interval)
    {
        interval = default;
        if (!TryParseTimePoint(startText, allowEndOfDay: false, out var start))
            return false;
        if (!TryParseTimePoint(endText, allowEndOfDay: true, out var end))
            return false;
        if (end <= start)
            return false;

        interval = new TimeInterval(start, end);
        return true;
    }

    public static bool TryParseRange(string rangeText, out TimeInterval interval)
    {
        interval = default;
        if (string.IsNullOrWhiteSpace(rangeText))
            return false;

        var parts = rangeText.Split(['-', '–', '—'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length == 2 && TryParse(parts[0], parts[1], out interval);
    }

    public static bool TryParseTimePoint(string text, bool allowEndOfDay, out TimeSpan result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Trim().Split(':');
        if (parts.Length != 2)
            return false;

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int hours) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minutes))
        {
            return false;
        }

        if (hours == 24 && minutes == 0 && allowEndOfDay)
        {
            result = EndOfDay;
            return true;
        }

        if (hours < 0 || hours > 23 || minutes < 0 || minutes > 59)
            return false;

        result = new TimeSpan(hours, minutes, 0);
        return true;
    }

    public static IReadOnlyList<TimeInterval> MergeAdjacentOrOverlapping(IEnumerable<TimeInterval> intervals)
    {
        var sorted = intervals.OrderBy(x => x).ToList();
        if (sorted.Count <= 1)
            return sorted;

        var merged = new List<TimeInterval>(sorted.Count) { sorted[0] };
        for (int i = 1; i < sorted.Count; i++)
        {
            var current = sorted[i];
            var last = merged[^1];
            if (current.Start <= last.End)
            {
                var maxEnd = current.End > last.End ? current.End : last.End;
                merged[^1] = new TimeInterval(last.Start, maxEnd);
            }
            else
            {
                merged.Add(current);
            }
        }

        return merged;
    }
}
