using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.Tests;

public sealed class YasnoPlannedOutagesParserTests
{
    private readonly YasnoPlannedOutagesParser _parser = new();

    [Fact]
    public void ParseSchedulesByDate_KyivCity60Queues_ParsesDefiniteSlotsAndSkipsWaitingTomorrow()
    {
        string json = """
        {
          "19.1": {
            "today": {
              "slots": [
                { "start": 0, "end": 180, "type": "Definite" },
                { "start": 180, "end": 420, "type": "NotPlanned" },
                { "start": 420, "end": 840, "type": "Definite" },
                { "start": 840, "end": 1050, "type": "NotPlanned" },
                { "start": 1050, "end": 1440, "type": "Definite" }
              ],
              "date": "2026-12-18T00:00:00+02:00",
              "status": "ScheduleApplies"
            },
            "tomorrow": {
              "slots": [],
              "date": "2026-12-19T00:00:00+02:00",
              "status": "WaitingForSchedule"
            },
            "updatedOn": "2026-12-17T20:15:03+00:00"
          },
          "60.1": {
            "today": {
              "slots": [
                { "start": 300, "end": 540, "type": "Definite" }
              ],
              "date": "2026-12-18T00:00:00+02:00",
              "status": "ScheduleApplies"
            },
            "tomorrow": {
              "slots": [],
              "date": "2026-12-19T00:00:00+02:00",
              "status": "WaitingForSchedule"
            },
            "updatedOn": "2026-12-17T20:15:03+00:00"
          }
        }
        """;

        var schedules = _parser.ParseSchedulesByDate(json);

        // Tomorrow must be omitted because status == WaitingForSchedule
        Assert.Single(schedules);
        Assert.False(schedules.ContainsKey(new DateOnly(2026, 12, 19)));

        var dec18 = schedules[new DateOnly(2026, 12, 18)];
        Assert.False(dec18.IsEmergencyShutdown);
        Assert.Equal(DateTimeOffset.Parse("2026-12-17T20:15:03+00:00"), dec18.PublishedAt);

        var q19 = dec18.GetIntervalsForQueue("19.1");
        Assert.Equal(3, q19.Count);
        Assert.Equal("00:00 - 03:00", q19[0].ToString());
        Assert.Equal("07:00 - 14:00", q19[1].ToString());
        Assert.Equal("17:30 - 24:00", q19[2].ToString());
        Assert.Equal(TimeInterval.EndOfDay, q19[2].End);

        var q60 = Assert.Single(dec18.GetIntervalsForQueue("60.1"));
        Assert.Equal("05:00 - 09:00", q60.ToString());
    }

    [Fact]
    public void ParseSchedulesByDate_TomorrowScheduleApplies_IncludesTomorrowDate()
    {
        string json = """
        {
          "31.1": {
            "today": {
              "slots": [{ "start": 60, "end": 180, "type": "Definite" }],
              "date": "2026-12-18T00:00:00+02:00",
              "status": "ScheduleApplies"
            },
            "tomorrow": {
              "slots": [{ "start": 510, "end": 690, "type": "Definite" }],
              "date": "2026-12-19T00:00:00+02:00",
              "status": "ScheduleApplies"
            },
            "updatedOn": "2026-12-18T18:00:00+00:00"
          }
        }
        """;

        var schedules = _parser.ParseSchedulesByDate(json);

        Assert.Equal(2, schedules.Count);
        Assert.Equal("08:30 - 11:30", Assert.Single(schedules[new DateOnly(2026, 12, 19)].GetIntervalsForQueue("31.1")).ToString());
    }

    [Fact]
    public void ParseSchedulesByDate_EmergencyShutdowns_FlagsScheduleAndEvaluatorShowsEmergency()
    {
        string json = """
        {
          "19.1": {
            "today": {
              "slots": [],
              "date": "2026-12-18T00:00:00+02:00",
              "status": "EmergencyShutdowns"
            },
            "updatedOn": "2026-12-18T10:00:00+00:00"
          }
        }
        """;

        var schedules = _parser.ParseSchedulesByDate(json);
        var dec18 = schedules[new DateOnly(2026, 12, 18)];
        Assert.True(dec18.IsEmergencyShutdown);

        var snapshot = ScheduleEvaluator.Evaluate(
            new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.FromHours(2)),
            "19.1",
            schedules);

        Assert.Equal(PowerIndicatorState.PowerOff, snapshot.IndicatorState);
        Assert.Equal("Екстрені відкл.", snapshot.Headline);
        Assert.Equal("графіки не діють", snapshot.Subtitle);
    }
}
