namespace KyivElectroWidget.Core.Models;

public sealed class DailySchedule
{
    public DateOnly TargetDate { get; }
    public DateTimeOffset PublishedAt { get; }
    public int? PostId { get; }
    public bool IsEmergencyShutdown { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<TimeInterval>> Queues { get; }

    public DailySchedule(
        DateOnly targetDate,
        DateTimeOffset publishedAt,
        IReadOnlyDictionary<string, IReadOnlyList<TimeInterval>> queues,
        int? postId = null,
        bool isEmergencyShutdown = false)
    {
        TargetDate = targetDate;
        PublishedAt = publishedAt;
        PostId = postId;
        IsEmergencyShutdown = isEmergencyShutdown;
        Queues = queues;
    }

    public IReadOnlyList<TimeInterval> GetIntervalsForQueue(string subQueue)
    {
        if (string.IsNullOrWhiteSpace(subQueue))
            return [];

        string normalized = SubQueueId.Normalize(subQueue);
        return Queues.TryGetValue(normalized, out var intervals)
            ? intervals
            : [];
    }
}
