using System.Globalization;
using System.Text.Json;
using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Parsing;

public sealed class YasnoPlannedOutagesParser
{
    /// <summary>
    /// Parses YASNO DTEK KEM <c>planned-outages</c> JSON (60 Kyiv City queues: <c>1.1</c>–<c>60.1</c>)
    /// into daily schedules keyed by Kyiv local <see cref="DateOnly"/>.
    /// Days marked <c>WaitingForSchedule</c> are omitted so unpublished tomorrow schedules are not mistaken for zero outages.
    /// </summary>
    public IReadOnlyDictionary<DateOnly, DailySchedule> ParseSchedulesByDate(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<DateOnly, DailySchedule>();

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            return new Dictionary<DateOnly, DailySchedule>();

        var queuesByDate = new Dictionary<DateOnly, Dictionary<string, IReadOnlyList<TimeInterval>>>();
        var updatedByDate = new Dictionary<DateOnly, DateTimeOffset>();
        var emergencyByDate = new Dictionary<DateOnly, bool>();

        foreach (var queueProp in doc.RootElement.EnumerateObject())
        {
            string normalizedQueue = SubQueueId.Normalize(queueProp.Name);
            if (!SubQueueId.IsValid(normalizedQueue) || queueProp.Value.ValueKind != JsonValueKind.Object)
                continue;

            DateTimeOffset queueUpdatedAt = DateTimeOffset.UtcNow;
            if (queueProp.Value.TryGetProperty("updatedOn", out var updatedEl) &&
                updatedEl.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(
                    updatedEl.GetString(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var parsedUpdated))
            {
                queueUpdatedAt = parsedUpdated;
            }

            ProcessDaySection(queueProp.Value, "today", normalizedQueue, queueUpdatedAt, queuesByDate, updatedByDate, emergencyByDate);
            ProcessDaySection(queueProp.Value, "tomorrow", normalizedQueue, queueUpdatedAt, queuesByDate, updatedByDate, emergencyByDate);
        }

        var result = new Dictionary<DateOnly, DailySchedule>(queuesByDate.Count);
        foreach (var (date, queues) in queuesByDate)
        {
            var publishedAt = updatedByDate.GetValueOrDefault(date, DateTimeOffset.UtcNow);
            bool isEmergency = emergencyByDate.GetValueOrDefault(date, false);
            result[date] = new DailySchedule(date, publishedAt, queues, isEmergencyShutdown: isEmergency);
        }

        return result;
    }

    private static void ProcessDaySection(
        JsonElement queueObject,
        string propertyName,
        string normalizedQueue,
        DateTimeOffset queueUpdatedAt,
        Dictionary<DateOnly, Dictionary<string, IReadOnlyList<TimeInterval>>> queuesByDate,
        Dictionary<DateOnly, DateTimeOffset> updatedByDate,
        Dictionary<DateOnly, bool> emergencyByDate)
    {
        if (!queueObject.TryGetProperty(propertyName, out var dayObj) || dayObj.ValueKind != JsonValueKind.Object)
            return;

        string status = dayObj.TryGetProperty("status", out var statusEl) && statusEl.ValueKind == JsonValueKind.String
            ? (statusEl.GetString() ?? string.Empty).Trim()
            : string.Empty;

        // Do not publish an empty day schedule when YASNO explicitly reports WaitingForSchedule
        if (status.Equals("WaitingForSchedule", StringComparison.OrdinalIgnoreCase))
            return;

        if (!dayObj.TryGetProperty("date", out var dateEl) ||
            dateEl.ValueKind != JsonValueKind.String ||
            !DateTimeOffset.TryParse(
                dateEl.GetString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var dateDto))
        {
            return;
        }

        DateOnly targetDate = DateOnly.FromDateTime(KyivTimeZone.ToKyivTime(dateDto).DateTime);
        bool isEmergency = status.Equals("EmergencyShutdowns", StringComparison.OrdinalIgnoreCase);

        var parsedIntervals = new List<TimeInterval>();
        if (dayObj.TryGetProperty("slots", out var slotsEl) && slotsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var slot in slotsEl.EnumerateArray())
            {
                if (slot.ValueKind != JsonValueKind.Object)
                    continue;

                string slotType = slot.TryGetProperty("type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String
                    ? (typeEl.GetString() ?? string.Empty).Trim()
                    : string.Empty;

                if (string.IsNullOrEmpty(slotType) ||
                    slotType.Equals("NotPlanned", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!slot.TryGetProperty("start", out var startEl) || !startEl.TryGetInt32(out int startMin) ||
                    !slot.TryGetProperty("end", out var endEl) || !endEl.TryGetInt32(out int endMin))
                {
                    continue;
                }

                if (startMin < 0 || startMin >= 1440 || endMin <= startMin || endMin > 1440)
                    continue;

                parsedIntervals.Add(new TimeInterval(
                    TimeSpan.FromMinutes(startMin),
                    TimeSpan.FromMinutes(endMin)));
            }
        }

        if (!queuesByDate.TryGetValue(targetDate, out var dayQueues))
        {
            dayQueues = new Dictionary<string, IReadOnlyList<TimeInterval>>(StringComparer.Ordinal);
            queuesByDate[targetDate] = dayQueues;
        }

        dayQueues[normalizedQueue] = TimeInterval.MergeAdjacentOrOverlapping(parsedIntervals);

        if (!updatedByDate.TryGetValue(targetDate, out var existingUpdated) || queueUpdatedAt > existingUpdated)
        {
            updatedByDate[targetDate] = queueUpdatedAt;
        }

        if (isEmergency)
        {
            emergencyByDate[targetDate] = true;
        }
    }
}
