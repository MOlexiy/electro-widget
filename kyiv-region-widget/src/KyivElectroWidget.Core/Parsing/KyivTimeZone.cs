using System.Globalization;

namespace KyivElectroWidget.Core.Parsing;

public static class KyivTimeZone
{
    private static readonly Lazy<TimeZoneInfo?> CachedTimeZone = new(ResolveTimeZone);

    public static DateTimeOffset ToKyivTime(DateTimeOffset timestamp)
    {
        var tz = CachedTimeZone.Value;
        if (tz is not null)
        {
            return TimeZoneInfo.ConvertTime(timestamp, tz);
        }

        return timestamp.ToOffset(TimeSpan.FromHours(2));
    }

    public static bool TryParseKyivLocalDateTime(string? text, out DateTimeOffset result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string[] formats =
        [
            "dd.MM.yyyy HH:mm",
            "dd.MM.yyyy H:mm",
            "dd.MM.yyyy HH:mm:ss",
            "yyyy-MM-dd HH:mm",
            "yyyy-MM-dd HH:mm:ss"
        ];

        if (!DateTime.TryParseExact(
                text.Trim(),
                formats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localDt))
        {
            return false;
        }

        var unspecified = DateTime.SpecifyKind(localDt, DateTimeKind.Unspecified);
        var tz = CachedTimeZone.Value;
        TimeSpan offset = tz?.GetUtcOffset(unspecified) ?? TimeSpan.FromHours(2);
        result = new DateTimeOffset(unspecified, offset);
        return true;
    }

    private static TimeZoneInfo? ResolveTimeZone()
    {
        foreach (string id in new[] { "FLE Standard Time", "Europe/Kyiv", "Europe/Kiev" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch
            {
                // Try next timezone ID
            }
        }

        return null;
    }
}
