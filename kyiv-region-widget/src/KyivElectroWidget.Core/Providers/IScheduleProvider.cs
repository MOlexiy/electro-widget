using KyivElectroWidget.Core.Models;

namespace KyivElectroWidget.Core.Providers;

public interface IScheduleProvider : IDisposable
{
    string ProviderId { get; }
    string DisplayName { get; }
    string ShortBadgePrefix { get; }
    string DefaultSubQueue { get; }
    string SourceDescription { get; }

    Task<IReadOnlyDictionary<DateOnly, DailySchedule>> FetchSchedulesAsync(
        CancellationToken cancellationToken = default);
}
