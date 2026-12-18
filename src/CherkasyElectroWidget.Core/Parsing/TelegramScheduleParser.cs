using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CherkasyElectroWidget.Core.Models;
using HtmlAgilityPack;

namespace CherkasyElectroWidget.Core.Parsing;

public sealed partial class TelegramScheduleParser
{
    private static readonly Dictionary<string, int> MonthMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["січня"] = 1, ["січень"] = 1, ["січні"] = 1,
        ["лютого"] = 2, ["лютий"] = 2, ["лютому"] = 2,
        ["березня"] = 3, ["березень"] = 3, ["березні"] = 3,
        ["квітня"] = 4, ["квітень"] = 4, ["квітні"] = 4,
        ["травня"] = 5, ["травень"] = 5, ["травні"] = 5,
        ["червня"] = 6, ["червень"] = 6, ["червні"] = 6,
        ["липня"] = 7, ["липень"] = 7, ["липні"] = 7,
        ["серпня"] = 8, ["серпень"] = 8, ["серпні"] = 8,
        ["вересня"] = 9, ["вересень"] = 9, ["вересні"] = 9,
        ["жовтня"] = 10, ["жовтень"] = 10, ["жовтні"] = 10,
        ["листопада"] = 11, ["листопад"] = 11, ["листопаді"] = 11,
        ["грудня"] = 12, ["грудень"] = 12, ["грудні"] = 12
    };

    private const string MonthsPattern =
        "січня|січень|січні|лютого|лютий|лютому|березня|березень|березні|" +
        "квітня|квітень|квітні|травня|травень|травні|червня|червень|червні|" +
        "липня|липень|липні|серпня|серпень|серпні|вересня|вересень|вересні|" +
        "жовтня|жовтень|жовтні|листопада|листопад|листопаді|грудня|грудень|грудні";

    [GeneratedRegex(@"(?i)(?:^|[^\p{L}])ГПВ(?:$|[^\p{L}])|Години\s+відсутності\s+електропостачання", RegexOptions.CultureInvariant)]
    private static partial Regex GpvMarkerRegex();

    [GeneratedRegex(@"(?i)Години\s+відсутності\s+електропостачання", RegexOptions.CultureInvariant)]
    private static partial Regex HoursHeaderRegex();

    [GeneratedRegex(@"(?i)(?:ГПВ|відключен\p{L}*|графік\p{L}*)[^\n]{0,80}(?:скасован|відмінен|не\s+застосов|без\s+відключен)|(?:скасован\p{L}*|відмінен\p{L}*)[^\n]{0,80}(?:ГПВ|відключен)", RegexOptions.CultureInvariant)]
    private static partial Regex CancellationRegex();

    [GeneratedRegex(@"(?i)(?:\bна\s+(?<day>[0-3]?\d)\s+(?<month>" + MonthsPattern + @")(?:\s+(?<year>20\d{2}))?\b)|(?:\b(?<day>[0-3]?\d)\s+(?<month>" + MonthsPattern + @")(?:\s+(?<year>20\d{2}))?\s+з\s+\d{1,2}:\d{2}\s+до\s+\d{1,2}:\d{2})", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualDateRegex();

    [GeneratedRegex(@"(?i)\b(?<day>[0-3]?\d)\s+(?<month>" + MonthsPattern + @")(?:\s+(?<year>20\d{2}))?\b", RegexOptions.CultureInvariant)]
    private static partial Regex GeneralDateRegex();

    [GeneratedRegex(@"\b(?<day>[0-3]?\d)\.(?<monthNum>0?\d|1[0-2])\.(?<year>20\d{2})\b", RegexOptions.CultureInvariant)]
    private static partial Regex NumericDateRegex();

    [GeneratedRegex(@"(?<!\d)(?<queue>[1-6]\.[12])(?!\d)\s*(?:підчерга|черга)?\s*[:\-–—]?\s*(?<intervals>\d{1,2}:\d{2}\s*[-–—−]\s*\d{1,2}:\d{2}(?:\s*[,;]\s*\d{1,2}:\d{2}\s*[-–—−]\s*\d{1,2}:\d{2}|\s+\d{1,2}:\d{2}\s*[-–—−]\s*\d{1,2}:\d{2})*)", RegexOptions.CultureInvariant)]
    private static partial Regex QueueEntryRegex();

    [GeneratedRegex(@"(?<start>\d{1,2}:\d{2})\s*[-–—−]\s*(?<end>\d{1,2}:\d{2})", RegexOptions.CultureInvariant)]
    private static partial Regex TimeIntervalRegex();

    /// <summary>
    /// Parses a Telegram channel HTML page (<c>https://t.me/s/pat_cherkasyoblenergo</c>),
    /// groups GPV schedule posts by their target date, and returns the freshest schedule for each date.
    /// </summary>
    public IReadOnlyDictionary<DateOnly, DailySchedule> ParseLatestSchedulesByDate(string html)
    {
        var allPosts = ParseAllSchedulePosts(html);

        return allPosts
            .GroupBy(s => s.TargetDate)
            .ToDictionary(
                g => g.Key,
                g => g
                    .OrderByDescending(s => s.PublishedAt)
                    .ThenByDescending(s => s.PostId ?? int.MinValue)
                    .First());
    }

    /// <summary>
    /// Extracts all valid GPV schedule posts found in the HTML in document order.
    /// </summary>
    public IReadOnlyList<DailySchedule> ParseAllSchedulePosts(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return [];

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var messageNodes = doc.DocumentNode.SelectNodes(
            "//div[contains(concat(' ', normalize-space(@class), ' '), ' tgme_widget_message ')]");

        if (messageNodes is null || messageNodes.Count == 0)
            return [];

        var results = new List<DailySchedule>();

        foreach (var msgNode in messageNodes)
        {
            var textNode = msgNode.SelectSingleNode(
                ".//div[contains(concat(' ', normalize-space(@class), ' '), ' tgme_widget_message_text ')]");
            if (textNode is null)
                continue;

            var timeNode = msgNode.SelectSingleNode(".//time[@datetime]");
            var datetimeAttr = timeNode?.GetAttributeValue("datetime", string.Empty);
            if (string.IsNullOrWhiteSpace(datetimeAttr) ||
                !DateTimeOffset.TryParse(datetimeAttr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var publishedAt))
            {
                continue;
            }

            int? postId = TryExtractPostId(msgNode.GetAttributeValue("data-post", string.Empty));
            string plainText = ExtractPlainTextWithNewlines(textNode);

            if (TryParsePostText(plainText, publishedAt, postId, out var schedule) && schedule is not null)
            {
                results.Add(schedule);
            }
        }

        return results;
    }

    public bool TryParsePostText(
        string plainText,
        DateTimeOffset publishedAt,
        int? postId,
        out DailySchedule? schedule)
    {
        schedule = null;
        if (string.IsNullOrWhiteSpace(plainText))
            return false;

        // 1. Must contain GPV markers ("ГПВ" or "Години відсутності електропостачання")
        if (!GpvMarkerRegex().IsMatch(plainText))
            return false;

        // 2. Parse sub-queues and intervals
        var queues = ParseQueues(plainText);

        // Guard against general news articles mentioning "ГПВ" without an actual schedule or cancellation
        bool hasHoursHeader = HoursHeaderRegex().IsMatch(plainText);
        bool hasCancellation = CancellationRegex().IsMatch(plainText);
        if (queues.Count == 0 && !hasHoursHeader && !hasCancellation)
            return false;

        // 3. Extract target date from post text
        if (!TryExtractTargetDate(plainText, publishedAt, out var targetDate))
            return false;

        schedule = new DailySchedule(targetDate, publishedAt, queues, postId);
        return true;
    }

    private static Dictionary<string, IReadOnlyList<TimeInterval>> ParseQueues(string text)
    {
        var temp = new Dictionary<string, List<TimeInterval>>(StringComparer.Ordinal);

        foreach (Match match in QueueEntryRegex().Matches(text))
        {
            string queueId = match.Groups["queue"].Value;
            if (!SubQueueId.IsValid(queueId))
                continue;

            string intervalsBlob = match.Groups["intervals"].Value;
            var parsedIntervals = new List<TimeInterval>();

            foreach (Match intervalMatch in TimeIntervalRegex().Matches(intervalsBlob))
            {
                string startStr = intervalMatch.Groups["start"].Value;
                string endStr = intervalMatch.Groups["end"].Value;

                if (TimeInterval.TryParse(startStr, endStr, out var interval))
                {
                    parsedIntervals.Add(interval);
                }
            }

            if (parsedIntervals.Count == 0)
                continue;

            if (!temp.TryGetValue(queueId, out var existing))
            {
                existing = [];
                temp[queueId] = existing;
            }

            existing.AddRange(parsedIntervals);
        }

        var result = new Dictionary<string, IReadOnlyList<TimeInterval>>(temp.Count, StringComparer.Ordinal);
        foreach (var (key, list) in temp)
        {
            result[key] = list.OrderBy(x => x).Distinct().ToList();
        }

        return result;
    }

    private static bool TryExtractTargetDate(string text, DateTimeOffset publishedAt, out DateOnly targetDate)
    {
        targetDate = default;

        // Search primarily in the header portion before the first queue entry so footer links don't interfere
        var firstQueueMatch = QueueEntryRegex().Match(text);
        string headerText = firstQueueMatch.Success ? text[..firstQueueMatch.Index] : text;

        var match = ContextualDateRegex().Match(headerText);
        if (!match.Success)
            match = ContextualDateRegex().Match(text);
        if (!match.Success)
            match = GeneralDateRegex().Match(headerText);
        if (!match.Success)
            match = GeneralDateRegex().Match(text);

        if (match.Success)
        {
            int day = int.Parse(match.Groups["day"].Value, CultureInfo.InvariantCulture);
            string monthName = match.Groups["month"].Value;
            if (!MonthMap.TryGetValue(monthName, out int month))
                return false;

            int year = ResolveYear(day, month, match.Groups["year"].Value, publishedAt);
            return TryCreateDateOnly(year, month, day, out targetDate);
        }

        var numericMatch = NumericDateRegex().Match(headerText);
        if (!numericMatch.Success)
            numericMatch = NumericDateRegex().Match(text);

        if (numericMatch.Success)
        {
            int day = int.Parse(numericMatch.Groups["day"].Value, CultureInfo.InvariantCulture);
            int month = int.Parse(numericMatch.Groups["monthNum"].Value, CultureInfo.InvariantCulture);
            int year = int.Parse(numericMatch.Groups["year"].Value, CultureInfo.InvariantCulture);
            return TryCreateDateOnly(year, month, day, out targetDate);
        }

        return false;
    }

    private static int ResolveYear(int day, int month, string explicitYear, DateTimeOffset publishedAt)
    {
        if (!string.IsNullOrWhiteSpace(explicitYear) &&
            int.TryParse(explicitYear, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedYear))
        {
            return parsedYear;
        }

        DateTimeOffset kyivPublished = ToKyivTime(publishedAt);
        int year = kyivPublished.Year;

        if (!TryCreateDateOnly(year, month, day, out var candidate))
        {
            // Handle Feb 29 when published in Dec of pre-leap year or Jan after leap year
            if (month == 2 && day == 29)
            {
                if (DateTime.IsLeapYear(year + 1))
                    return year + 1;
                if (DateTime.IsLeapYear(year - 1))
                    return year - 1;
            }
            return year;
        }

        double diffDays = (candidate.ToDateTime(TimeOnly.MinValue) - kyivPublished.Date).TotalDays;
        if (diffDays < -180)
            return year + 1;
        if (diffDays > 180)
            return year - 1;

        return year;
    }

    private static bool TryCreateDateOnly(int year, int month, int day, out DateOnly date)
    {
        date = default;
        if (year < 2000 || year > 2100 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
            return false;

        date = new DateOnly(year, month, day);
        return true;
    }

    public static DateTimeOffset ToKyivTime(DateTimeOffset timestamp)
    {
        try
        {
            var tz = TryFindKyivTimeZone();
            if (tz is not null)
                return TimeZoneInfo.ConvertTime(timestamp, tz);
        }
        catch
        {
            // Fallback to UTC+2
        }

        return timestamp.ToOffset(TimeSpan.FromHours(2));
    }

    private static TimeZoneInfo? TryFindKyivTimeZone()
    {
        foreach (string id in new[] { "FLE Standard Time", "Europe/Kyiv", "Europe/Kiev" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch
            {
                // Try next ID
            }
        }

        return null;
    }

    private static int? TryExtractPostId(string? dataPost)
    {
        if (string.IsNullOrWhiteSpace(dataPost))
            return null;

        int slashIndex = dataPost.LastIndexOf('/');
        string rawId = slashIndex >= 0 ? dataPost[(slashIndex + 1)..] : dataPost;

        return int.TryParse(rawId, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            ? id
            : null;
    }

    private static string ExtractPlainTextWithNewlines(HtmlNode root)
    {
        var sb = new StringBuilder();
        AppendNodeText(root, sb);
        return sb.ToString()
            .Replace('\u00A0', ' ')
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Trim();
    }

    private static void AppendNodeText(HtmlNode node, StringBuilder sb)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            string decoded = HtmlEntity.DeEntitize(node.InnerText);
            sb.Append(decoded);
            return;
        }

        if (node.NodeType != HtmlNodeType.Element && node.NodeType != HtmlNodeType.Document)
            return;

        if (node.Name.Equals("br", StringComparison.OrdinalIgnoreCase))
        {
            sb.Append('\n');
            return;
        }

        bool isBlock = node.Name.Equals("p", StringComparison.OrdinalIgnoreCase) ||
                       node.Name.Equals("div", StringComparison.OrdinalIgnoreCase);

        if (isBlock && sb.Length > 0 && sb[^1] != '\n')
            sb.Append('\n');

        foreach (var child in node.ChildNodes)
        {
            AppendNodeText(child, sb);
        }

        if (isBlock && sb.Length > 0 && sb[^1] != '\n')
            sb.Append('\n');
    }
}
