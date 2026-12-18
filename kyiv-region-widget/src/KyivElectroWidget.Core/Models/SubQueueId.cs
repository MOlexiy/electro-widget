using System.Text.RegularExpressions;

namespace KyivElectroWidget.Core.Models;

public static partial class SubQueueId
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

    private static readonly HashSet<string> StandardSet = new(All, StringComparer.Ordinal);

    [GeneratedRegex(@"^(?:[1-9]\d?)\.(?:[1-9])$", RegexOptions.CultureInvariant)]
    private static partial Regex AnyQueueRegex();

    public static bool IsValidStandard(string? subQueue) =>
        !string.IsNullOrWhiteSpace(subQueue) && StandardSet.Contains(Normalize(subQueue));

    /// <summary>
    /// Validates both standard 12-queue IDs (<c>1.1</c>–<c>6.2</c>) and Kyiv City's 60 address queues (<c>1.1</c>–<c>60.1</c>).
    /// </summary>
    public static bool IsValid(string? subQueue)
    {
        if (string.IsNullOrWhiteSpace(subQueue))
            return false;

        string normalized = Normalize(subQueue);
        return StandardSet.Contains(normalized) || AnyQueueRegex().IsMatch(normalized);
    }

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
