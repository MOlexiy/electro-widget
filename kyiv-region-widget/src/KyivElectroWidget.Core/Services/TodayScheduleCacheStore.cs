using System.Globalization;
using System.Text.Json;
using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Services;

public sealed class CachedDayScheduleDto
{
    public string TargetDate { get; set; } = string.Empty;
    public string? ProviderId { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
    public Dictionary<string, List<string>> Queues { get; set; } = new(StringComparer.Ordinal);
}

public sealed class TodayScheduleCacheStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _cacheFilePath;

    public string CacheFilePath => _cacheFilePath;

    public TodayScheduleCacheStore(string cacheFilePath)
    {
        _cacheFilePath = cacheFilePath;
    }

    public DailySchedule? TryLoad(DateOnly expectedDate, string? expectedProviderId = null)
    {
        try
        {
            if (!File.Exists(_cacheFilePath))
                return null;

            string json = File.ReadAllText(_cacheFilePath);
            var dto = JsonSerializer.Deserialize<CachedDayScheduleDto>(json, JsonOptions);
            if (dto is null ||
                !DateOnly.TryParseExact(dto.TargetDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate) ||
                parsedDate != expectedDate)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(expectedProviderId) &&
                !string.IsNullOrWhiteSpace(dto.ProviderId) &&
                !string.Equals(dto.ProviderId, expectedProviderId, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var queues = new Dictionary<string, IReadOnlyList<TimeInterval>>(StringComparer.Ordinal);
            foreach (var (queueId, rangeList) in dto.Queues)
            {
                var parsed = new List<TimeInterval>();
                foreach (string range in rangeList)
                {
                    if (TimeInterval.TryParseRange(range, out var interval))
                    {
                        parsed.Add(interval);
                    }
                }
                queues[queueId] = parsed;
            }

            return new DailySchedule(parsedDate, dto.PublishedAt, queues);
        }
        catch
        {
            return null;
        }
    }

    public void Save(DailySchedule schedule, string? providerId = null)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_cacheFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var dto = new CachedDayScheduleDto
            {
                TargetDate = schedule.TargetDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ProviderId = providerId,
                PublishedAt = schedule.PublishedAt,
                Queues = schedule.Queues.ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value.Select(i => i.ToString()).ToList(),
                    StringComparer.Ordinal)
            };

            string json = JsonSerializer.Serialize(dto, JsonOptions);
            File.WriteAllText(_cacheFilePath, json);
        }
        catch
        {
            // Ignore transient IO failures
        }
    }
}
