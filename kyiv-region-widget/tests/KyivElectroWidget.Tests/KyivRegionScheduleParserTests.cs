using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Parsing;

namespace KyivElectroWidget.Tests;

public sealed class KyivRegionScheduleParserTests
{
    private readonly KyivRegionScheduleParser _parser = new();

    [Fact]
    public void ParseSchedulesByDate_Gpv51RealPattern_MergesHalfHourAndFullHourOutages()
    {
        // 1797544800 = 2026-12-17T22:00:00Z = 2026-12-18T00:00:00+02:00 (Kyiv)
        string json = """
        {
          "regionId": "kyiv-region",
          "lastUpdated": "2026-12-18T09:06:06.410Z",
          "fact": {
            "data": {
              "1797544800": {
                "GPV5.1": {
                  "1": "yes", "2": "yes", "3": "yes", "4": "yes",
                  "5": "yes", "6": "yes", "7": "yes", "8": "yes",
                  "9": "second",
                  "10": "no",
                  "11": "no",
                  "12": "yes", "13": "yes", "14": "yes",
                  "15": "second",
                  "16": "no", "17": "no", "18": "no", "19": "no", "20": "no",
                  "21": "yes", "22": "yes", "23": "yes", "24": "yes"
                }
              }
            },
            "update": "18.12.2026 08:47",
            "today": 1797544800
          }
        }
        """;

        var schedules = _parser.ParseSchedulesByDate(json);

        var targetDate = new DateOnly(2026, 12, 18);
        Assert.True(schedules.TryGetValue(targetDate, out var schedule));
        Assert.NotNull(schedule);

        // Verify fact.update ("18.12.2026 08:47" Kyiv time) was used as PublishedAt
        var expectedPub = new DateTimeOffset(2026, 12, 18, 8, 47, 0, TimeSpan.FromHours(2));
        Assert.Equal(expectedPub, schedule.PublishedAt);

        var intervals = schedule.GetIntervalsForQueue("5.1");
        Assert.Equal(2, intervals.Count);
        Assert.Equal("08:30 - 11:00", intervals[0].ToString());
        Assert.Equal("14:30 - 20:00", intervals[1].ToString());

        // Also accessible via "GPV5.1"
        Assert.Equal(2, schedule.GetIntervalsForQueue("GPV5.1").Count);
    }

    [Fact]
    public void ParseSchedulesByDate_FirstSecondAdjacentAnd2400End_MergesContiguousHalfHours()
    {
        // Hour 1 "first" -> 00:00 - 00:30
        // Hour 8 "second" (07:30-08:00) + Hour 9 "first" (08:00-08:30) -> 07:30 - 08:30
        // Hour 24 "second" -> 23:30 - 24:00
        string json = """
        {
          "lastUpdated": "2026-12-18T10:00:00Z",
          "fact": {
            "data": {
              "1797544800": {
                "GPV1.2": {
                  "1": "first",
                  "2": "yes", "3": "yes", "4": "yes", "5": "yes", "6": "yes", "7": "yes",
                  "8": "second",
                  "9": "first",
                  "10": "yes", "11": "yes", "12": "yes", "13": "yes", "14": "yes",
                  "15": "yes", "16": "yes", "17": "yes", "18": "yes", "19": "yes",
                  "20": "yes", "21": "yes", "22": "yes", "23": "yes",
                  "24": "second"
                }
              }
            }
          }
        }
        """;

        var schedule = _parser.ParseSchedulesByDate(json)[new DateOnly(2026, 12, 18)];
        var q12 = schedule.GetIntervalsForQueue("1.2");

        Assert.Equal(3, q12.Count);
        Assert.Equal("00:00 - 00:30", q12[0].ToString());
        Assert.Equal("07:30 - 08:30", q12[1].ToString());
        Assert.Equal("23:30 - 24:00", q12[2].ToString());
        Assert.Equal(TimeInterval.EndOfDay, q12[2].End);
    }

    [Fact]
    public void ParseSchedulesByDate_MaybeMfirstMsecondStates_RespectsIncludePossibleOutagesFlag()
    {
        string json = """
        {
          "lastUpdated": "2026-12-18T10:00:00Z",
          "fact": {
            "data": {
              "1797544800": {
                "GPV5.1": {
                  "6": "msecond",
                  "7": "maybe",
                  "8": "mfirst",
                  "12": "no"
                }
              }
            }
          }
        }
        """;

        // Default: includePossibleOutages = true -> 05:30-06:00 + 06:00-07:00 + 07:00-07:30 = 05:30 - 07:30, plus 11:00 - 12:00
        var withPossible = new KyivRegionScheduleParser(includePossibleOutages: true)
            .ParseSchedulesByDate(json)[new DateOnly(2026, 12, 18)]
            .GetIntervalsForQueue("5.1");

        Assert.Equal(2, withPossible.Count);
        Assert.Equal("05:30 - 07:30", withPossible[0].ToString());
        Assert.Equal("11:00 - 12:00", withPossible[1].ToString());

        // Strict confirmed only: includePossibleOutages = false -> only 11:00 - 12:00
        var confirmedOnly = new KyivRegionScheduleParser(includePossibleOutages: false)
            .ParseSchedulesByDate(json)[new DateOnly(2026, 12, 18)]
            .GetIntervalsForQueue("5.1");

        var single = Assert.Single(confirmedOnly);
        Assert.Equal("11:00 - 12:00", single.ToString());
    }

    [Fact]
    public void ParseSchedulesByDate_TodayAndTomorrowTimestamps_ParsesBothKyivDates()
    {
        // 1797544800 = 2026-12-18 00:00 Kyiv
        // 1797631200 = 2026-12-19 00:00 Kyiv (+86400s)
        string json = """
        {
          "lastUpdated": "2026-12-18T20:00:00Z",
          "fact": {
            "data": {
              "1797544800": {
                "GPV5.1": { "10": "no" }
              },
              "1797631200": {
                "GPV5.1": { "15": "first", "20": "no" }
              }
            },
            "update": "18.12.2026 21:50"
          }
        }
        """;

        var schedules = _parser.ParseSchedulesByDate(json);

        Assert.Equal(2, schedules.Count);
        Assert.Equal("09:00 - 10:00", Assert.Single(schedules[new DateOnly(2026, 12, 18)].GetIntervalsForQueue("5.1")).ToString());

        var tomorrow = schedules[new DateOnly(2026, 12, 19)].GetIntervalsForQueue("5.1");
        Assert.Equal(2, tomorrow.Count);
        Assert.Equal("14:00 - 14:30", tomorrow[0].ToString());
        Assert.Equal("19:00 - 20:00", tomorrow[1].ToString());
    }
}
