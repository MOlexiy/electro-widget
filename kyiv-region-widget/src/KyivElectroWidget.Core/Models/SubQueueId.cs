namespace KyivElectroWidget.Core.Models;

public static class SubQueueId
{
    public static readonly IReadOnlyList<string> All =
    [
        "1.1", "1.2",
        "2.1", "2.2",
        "3.1", "3.2",
        "4.1", "4.2",
        "5.1", "5.2",
        "6.1", "6.2"
    ];

    private static readonly HashSet<string> ValidSet = new(All, StringComparer.Ordinal);

    public static bool IsValid(string? subQueue) =>
        !string.IsNullOrWhiteSpace(subQueue) && ValidSet.Contains(Normalize(subQueue));

    public static string Normalize(string subQueue)
    {
        string trimmed = subQueue.Trim();
        if (trimmed.StartsWith("GPV", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[3..].Trim();
        }
        return trimmed;
    }
}
