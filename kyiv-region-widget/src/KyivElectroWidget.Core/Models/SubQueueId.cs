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

    public static readonly IReadOnlyList<string> Integer12 =
    [
        "1", "2", "3", "4", "5", "6",
        "7", "8", "9", "10", "11", "12"
    ];

    public static readonly IReadOnlyList<string> DniproDnem18 =
        Enumerable.Range(1, 18).Select(i => $"{i}.1").ToArray();

    public static readonly IReadOnlyList<string> KyivCity60 =
        Enumerable.Range(1, 60).Select(i => $"{i}.1").ToArray();

    private static readonly HashSet<string> StandardSet = new(All, StringComparer.Ordinal);

    [GeneratedRegex(@"^(?:[1-9]\d?)\.(?:[1-9])$", RegexOptions.CultureInvariant)]
    private static partial Regex AnyQueueRegex();

    [GeneratedRegex(@"^(?:[1-9]|1[0-2])$", RegexOptions.CultureInvariant)]
    private static partial Regex IntegerQueueRegex();

    public static bool IsValidStandard(string? subQueue) =>
        !string.IsNullOrWhiteSpace(subQueue) && StandardSet.Contains(Normalize(subQueue));

    /// <summary>
    /// Validates standard 12-queue IDs (<c>1.1</c>–<c>6.2</c>), Kyiv/Dnipro queues (<c>1.1</c>–<c>60.1</c>),
    /// and Chernivtsi integer queues (<c>1</c>–<c>12</c>).
    /// </summary>
    public static bool IsValid(string? subQueue)
    {
        if (string.IsNullOrWhiteSpace(subQueue))
            return false;

        string normalized = Normalize(subQueue);
        return StandardSet.Contains(normalized) ||
               AnyQueueRegex().IsMatch(normalized) ||
               IntegerQueueRegex().IsMatch(normalized);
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
