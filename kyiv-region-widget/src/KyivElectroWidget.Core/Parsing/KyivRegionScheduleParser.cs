using System.Globalization;
using System.Text.Json;
using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Parsing;

public sealed class KyivRegionScheduleParser
{
    private readonly bool _includePossibleOutages;

    public KyivRegionScheduleParser(bool includePossibleOutages = true)
    {
        _includePossibleOutages = includePossibleOutages;
    }

    /// <summary>
    /// Parses DTEK Kyiv Region JSON (<c>kyiv-region.json</c> from <c>outage-data-ua</c>)
    /// into daily schedules keyed by Kyiv local <see cref="DateOnly"/>.
    /// </summary>
    public IReadOnlyDictionary<DateOnly, DailySchedule> ParseSchedulesByDate(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<DateOnly, DailySchedule>();

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (!root.TryGetProperty("fact", out var factElement) ||
            factElement.ValueKind != JsonValueKind.Object ||
            !factElement.TryGetProperty("data", out var dataElement) ||
            dataElement.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<DateOnly, DailySchedule>();
        }

        DateTimeOffset publishedAt = ResolvePublishedTimestamp(root, factElement);
        var schedules = new Dictionary<DateOnly, DailySchedule>();

        foreach (var dateProp in dataElement.EnumerateObject())
        {
            if (!long.TryParse(dateProp.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out long unixSeconds))
                continue;

            if (dateProp.Value.ValueKind != JsonValueKind.Object)
                continue;

            DateTimeOffset kyivMidnight = KyivTimeZone.ToKyivTime(DateTimeOffset.FromUnixTimeSeconds(unixSeconds));
            DateOnly targetDate = DateOnly.FromDateTime(kyivMidnight.DateTime);

            var queues = ParseDayQueues(dateProp.Value);
            schedules[targetDate] = new DailySchedule(targetDate, publishedAt, queues);
        }

        return schedules;
    }

    private Dictionary<string, IReadOnlyList<TimeInterval>> ParseDayQueues(JsonElement dayObject)
    {
        var result = new Dictionary<string, IReadOnlyList<TimeInterval>>(StringComparer.Ordinal);

        foreach (var groupProp in dayObject.EnumerateObject())
        {
            string normalizedQueue = SubQueueId.Normalize(groupProp.Name);
            if (!SubQueueId.IsValid(normalizedQueue) || groupProp.Value.ValueKind != JsonValueKind.Object)
                continue;

            result[normalizedQueue] = ParseGroupHoursToIntervals(groupProp.Value);
        }

        return result;
    }

    private IReadOnlyList<TimeInterval> ParseGroupHoursToIntervals(JsonElement hoursObject)
    {
        Span<bool> halfHourOff = stackalloc bool[48];

        foreach (var hourProp in hoursObject.EnumerateObject())
        {
            if (!int.TryParse(hourProp.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int hour1Based) ||
                hour1Based < 1 || hour1Based > 24)
            {
                continue;
            }

            if (hourProp.Value.ValueKind != JsonValueKind.String)
                continue;

            string? rawState = hourProp.Value.GetString();
            var (firstHalfOff, secondHalfOff) = MapHourState(rawState);

            int baseSlot = (hour1Based - 1) * 2;
            halfHourOff[baseSlot] = firstHalfOff;
            halfHourOff[baseSlot + 1] = secondHalfOff;
        }

        var intervals = new List<TimeInterval>();
        int slot = 0;
        while (slot < 48)
        {
            if (!halfHourOff[slot])
            {
                slot++;
                continue;
            }

            int startSlot = slot;
            while (slot < 48 && halfHourOff[slot])
            {
                slot++;
            }

            var start = TimeSpan.FromMinutes(startSlot * 30);
            var end = TimeSpan.FromMinutes(slot * 30);
            intervals.Add(new TimeInterval(start, end));
        }

        return intervals;
    }

    private (bool FirstHalfOff, bool SecondHalfOff) MapHourState(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
            return (false, false);

        return state.Trim().ToLowerInvariant() switch
        {
            "yes" => (false, false),
            "no" => (true, true),
            "first" => (true, false),
            "second" => (false, true),
            "maybe" => (_includePossibleOutages, _includePossibleOutages),
            "mfirst" => (_includePossibleOutages, false),
            "msecond" => (false, _includePossibleOutages),
            _ => (false, false)
        };
    }

    private static DateTimeOffset ResolvePublishedTimestamp(JsonElement root, JsonElement factElement)
    {
        if (factElement.TryGetProperty("update", out var factUpdateEl) &&
            factUpdateEl.ValueKind == JsonValueKind.String &&
            KyivTimeZone.TryParseKyivLocalDateTime(factUpdateEl.GetString(), out var factUpdated))
        {
            return factUpdated;
        }

        if (root.TryGetProperty("lastUpdated", out var lastUpdatedEl) &&
            lastUpdatedEl.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(
                lastUpdatedEl.GetString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var lastUpdated))
        {
            return lastUpdated;
        }

        return DateTimeOffset.UtcNow;
    }
}
