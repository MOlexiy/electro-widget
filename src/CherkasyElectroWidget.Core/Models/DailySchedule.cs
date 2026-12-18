namespace CherkasyElectroWidget.Core.Models;

public sealed class DailySchedule
{
    public DateOnly TargetDate { get; }
    public DateTimeOffset PublishedAt { get; }
    public int? PostId { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<TimeInterval>> Queues { get; }

    public DailySchedule(
        DateOnly targetDate,
        DateTimeOffset publishedAt,
        IReadOnlyDictionary<string, IReadOnlyList<TimeInterval>> queues,
        int? postId = null)
    {
        TargetDate = targetDate;
        PublishedAt = publishedAt;
        PostId = postId;
        Queues = queues;
    }

    /// <summary>
    /// Returns intervals for the given sub-queue from THIS schedule update.
    /// If the sub-queue is absent in the latest post for the day, returns empty list
    /// (meaning no outages remain for that sub-queue).
    /// </summary>
    public IReadOnlyList<TimeInterval> GetIntervalsForQueue(string subQueue)
    {
        if (string.IsNullOrWhiteSpace(subQueue))
            return [];

        return Queues.TryGetValue(subQueue.Trim(), out var intervals)
            ? intervals
            : [];
    }
}
