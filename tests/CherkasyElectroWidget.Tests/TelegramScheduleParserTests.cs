using CherkasyElectroWidget.Core.Models;
using CherkasyElectroWidget.Core.Parsing;
using CherkasyElectroWidget.Core.Services;

namespace CherkasyElectroWidget.Tests;

public sealed class TelegramScheduleParserTests
{
    private readonly TelegramScheduleParser _parser = new();

    private static string BuildTelegramHtml(params (int PostId, string PublishedIso, string InnerHtml)[] messages)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<html><body><section class=\"tgme_channel_history\">");

        foreach (var (postId, publishedIso, innerHtml) in messages)
        {
            sb.AppendLine($"""
                <div class="tgme_widget_message_wrap">
                  <div class="tgme_widget_message js-widget_message" data-post="pat_cherkasyoblenergo/{postId}">
                    <div class="tgme_widget_message_bubble">
                      <div class="tgme_widget_message_text js-message_text" dir="auto">{innerHtml}</div>
                      <div class="tgme_widget_message_footer">
                        <a class="tgme_widget_message_date" href="https://t.me/pat_cherkasyoblenergo/{postId}">
                          <time datetime="{publishedIso}">12:00</time>
                        </a>
                      </div>
                    </div>
                  </div>
                </div>
                """);
        }

        sb.AppendLine("</section></body></html>");
        return sb.ToString();
    }

    [Fact]
    public void ParseLatestSchedules_FullSchedule_ParsesAll12QueuesAndTargetDate()
    {
        string postHtml = """
            Через постійні ворожі обстріли та наслідки попередніх ракетно-дронових атак за розпорядженням НЕК «Укренерго» 18 грудня з 00:00 до 24:00 у Черкаській області будуть застосовані графіки погодинних відключень (ГПВ).<br/><br/>
            Години відсутності електропостачання для всіх споживачів Черкаської області:<br/><br/>
            1.1 00:00 - 02:00, 06:00 - 08:00, 10:00 - 14:00, 17:00 - 20:00<br/><br/>
            1.2 00:00 - 03:00, 06:00 - 09:00, 11:00 - 15:00, 18:00 - 21:00<br/><br/>
            2.1 06:00 - 08:00, 11:00 - 14:00, 16:00 - 20:00<br/><br/>
            2.2 00:00 - 03:00, 07:00 - 09:00, 12:00 - 15:00, 17:00 - 21:00<br/><br/>
            3.1 01:00 - 03:00, 06:00 - 09:00, 12:00 - 16:00, 18:00 - 22:00<br/><br/>
            3.2 02:00 - 04:00, 08:00 - 11:00, 13:00 - 17:00, 19:00 - 22:00<br/><br/>
            4.1 01:00 - 04:00, 08:00 - 10:00, 13:00 - 16:00, 19:00 - 22:00<br/><br/>
            4.2 03:00 - 05:00, 08:00 - 11:00, 14:00 - 17:00, 20:00 - 23:00<br/><br/>
            5.1 04:00 - 06:00, 09:00 - 12:00, 14:00 - 18:00, 21:00 - 24:00<br/><br/>
            5.2 00:00 - 01:00, 09:00 - 13:00, 15:00 - 19:00, 22:00 - 24:00<br/><br/>
            6.1 04:00 - 06:00, 09:00 - 12:00, 15:00 - 18:00, 21:00 - 24:00<br/><br/>
            6.2 00:00 - 01:00, 05:00 - 07:00, 10:00 - 13:00, 16:00 - 19:00, 22:00 - 24:00
            """;

        string html = BuildTelegramHtml((2200, "2026-12-17T20:09:09+00:00", postHtml));

        var schedules = _parser.ParseLatestSchedulesByDate(html);

        var targetDate = new DateOnly(2026, 12, 18);
        Assert.Single(schedules);
        Assert.True(schedules.TryGetValue(targetDate, out var schedule));
        Assert.NotNull(schedule);
        Assert.Equal(12, schedule.Queues.Count);
        Assert.Equal(DateTimeOffset.Parse("2026-12-17T20:09:09+00:00"), schedule.PublishedAt);

        var q31 = schedule.GetIntervalsForQueue("3.1");
        Assert.Equal(4, q31.Count);
        Assert.Equal("01:00 - 03:00", q31[0].ToString());
        Assert.Equal("18:00 - 22:00", q31[3].ToString());
    }

    [Fact]
    public void ParseLatestSchedules_PartialEveningUpdate_OmittedQueuesHaveNoOutagesAndDoNotUseOlderPost()
    {
        string morningPost = """
            Оновлення графіка погодинних відключень (ГПВ) на 17 грудня<br/><br/>
            Години відсутності електропостачання для всіх споживачів Черкаської області:<br/><br/>
            1.1 10:00 - 14:00, 16:00 - 20:00<br/><br/>
            1.2 11:00 - 15:00, 17:00 - 20:00<br/><br/>
            2.1 10:00 - 14:00, 16:00 - 20:00, 22:00 - 24:00<br/><br/>
            3.1 12:00 - 16:00, 18:00 - 21:00<br/><br/>
            3.2 13:00 - 17:00, 19:00 - 22:00
            """;

        // Evening update omits 1.1, 1.2, and 3.1 completely
        string eveningUpdate = """
            Оновлення графіка погодинних відключень (ГПВ) на 17 грудня<br/><br/>
            Години відсутності електропостачання для всіх споживачів Черкаської області:<br/><br/>
            2.1 22:00 - 24:00<br/><br/>
            2.2 23:00 - 24:00<br/><br/>
            3.2 19:00 - 23:00
            """;

        string html = BuildTelegramHtml(
            (2197, "2026-12-17T09:46:38+00:00", morningPost),
            (2199, "2026-12-17T20:02:17+00:00", eveningUpdate));

        var schedules = _parser.ParseLatestSchedulesByDate(html);
        var dec17 = schedules[new DateOnly(2026, 12, 17)];

        Assert.Equal(2199, dec17.PostId);

        // Omitted queues MUST return empty intervals (not old intervals from post 2197)
        Assert.Empty(dec17.GetIntervalsForQueue("1.1"));
        Assert.Empty(dec17.GetIntervalsForQueue("1.2"));
        Assert.Empty(dec17.GetIntervalsForQueue("3.1"));

        // Present queues reflect the new evening intervals
        var q32 = Assert.Single(dec17.GetIntervalsForQueue("3.2"));
        Assert.Equal("19:00 - 23:00", q32.ToString());
    }

    [Fact]
    public void ParseLatestSchedules_GopAndGeneralNewsPosts_AreIgnored()
    {
        string gopPost = """
            Відповідно до команди НЕК &quot;Укренерго&quot; для промисловості та бізнесу Черкаської області 18 грудня з 00:00 до 24:00 будуть застосовані графіки обмеження потужності (ГОП).&nbsp;
            """;

        string newsPost = """
            Надійність електропостачання починається з належного технічного обслуговування трансформаторних підстанцій (ТП 6–20/0,4 кВ) 17 грудня.
            """;

        string newsMentioningGpvAcronymOnly = """
            Нагадуємо споживачам: дізнатися свою чергу ГПВ станом на 18 грудня можна в особистому кабінеті на сайті товариства.
            """;

        string html = BuildTelegramHtml(
            (2181, "2026-12-16T07:17:32+00:00", newsPost),
            (2198, "2026-12-17T18:54:01+00:00", gopPost),
            (2201, "2026-12-17T21:00:00+00:00", newsMentioningGpvAcronymOnly));

        var schedules = _parser.ParseLatestSchedulesByDate(html);

        Assert.Empty(schedules);
    }

    [Fact]
    public void ParseLatestSchedules_SimultaneousTodayAndTomorrowSchedules_GroupsAndPicksFreshestForEachDate()
    {
        string todayMorning = """
            Оновлення графіка погодинних відключень (ГПВ) на 17 грудня<br/><br/>
            Години відсутності електропостачання:<br/>
            3.1 06:00 - 09:00, 12:00 - 16:00, 18:00 - 21:00
            """;

        string gopTomorrow = """
            Відповідно до команди НЕК "Укренерго" для промисловості та бізнесу 18 грудня з 00:00 до 24:00 будуть застосовані графіки обмеження потужності (ГОП).
            """;

        string tomorrowInitial = """
            За розпорядженням НЕК «Укренерго» 18 грудня з 00:00 до 24:00 у Черкаській області будуть застосовані графіки погодинних відключень (ГПВ).<br/><br/>
            Години відсутності електропостачання:<br/>
            3.1 01:00 - 03:00, 12:00 - 16:00
            """;

        string todayEvening = """
            Оновлення графіка погодинних відключень (ГПВ) на 17 грудня<br/><br/>
            Години відсутності електропостачання:<br/>
            3.1 18:00 - 20:00
            """;

        string tomorrowUpdated = """
            Оновлення графіка погодинних відключень (ГПВ) на 18 грудня<br/><br/>
            Години відсутності електропостачання:<br/>
            3.1 01:00 - 03:00, 06:00 - 09:00, 12:00 - 16:00, 18:00 - 22:00
            """;

        string html = BuildTelegramHtml(
            (2190, "2026-12-17T06:54:58+00:00", todayMorning),
            (2198, "2026-12-17T18:54:01+00:00", gopTomorrow),
            (2199, "2026-12-17T19:30:00+00:00", tomorrowInitial),
            (2200, "2026-12-17T20:02:17+00:00", todayEvening),
            (2201, "2026-12-17T21:15:00+00:00", tomorrowUpdated));

        var schedules = _parser.ParseLatestSchedulesByDate(html);

        Assert.Equal(2, schedules.Count);

        var today = schedules[new DateOnly(2026, 12, 17)];
        Assert.Equal(2200, today.PostId);
        Assert.Equal("18:00 - 20:00", Assert.Single(today.GetIntervalsForQueue("3.1")).ToString());

        var tomorrow = schedules[new DateOnly(2026, 12, 18)];
        Assert.Equal(2201, tomorrow.PostId);
        Assert.Equal(4, tomorrow.GetIntervalsForQueue("3.1").Count);
    }

    [Fact]
    public void ParseLatestSchedules_HalfHourAndEndOfDay2400Intervals_ParsesExactTimeSpans()
    {
        string postHtml = """
            Оновлення графіка погодинних відключень (ГПВ) на 17 грудня<br/><br/>
            Години відсутності електропостачання для всіх споживачів Черкаської області:<br/><br/>
            1.1 06:30 - 10:00<br/><br/>
            3.1 06:00 - 09:00, 09:30 - 10:00, 12:00 - 16:00<br/><br/>
            4.1 12:30 - 16:00, 18:00 - 22:00<br/><br/>
            5.1 14:00 - 18:00, 21:00 - 24:00<br/><br/>
            6.2 22:30 - 24:00
            """;

        string html = BuildTelegramHtml((2197, "2026-12-17T09:46:38+00:00", postHtml));

        var schedule = _parser.ParseLatestSchedulesByDate(html)[new DateOnly(2026, 12, 17)];

        var q11 = Assert.Single(schedule.GetIntervalsForQueue("1.1"));
        Assert.Equal(new TimeSpan(6, 30, 0), q11.Start);
        Assert.Equal(new TimeSpan(10, 0, 0), q11.End);

        var q31 = schedule.GetIntervalsForQueue("3.1");
        Assert.Equal(3, q31.Count);
        Assert.Equal(new TimeSpan(9, 30, 0), q31[1].Start);
        Assert.Equal(new TimeSpan(10, 0, 0), q31[1].End);

        var q41 = schedule.GetIntervalsForQueue("4.1");
        Assert.Equal("12:30 - 16:00", q41[0].ToString());

        var q51 = schedule.GetIntervalsForQueue("5.1");
        Assert.Equal(TimeSpan.FromHours(21), q51[1].Start);
        Assert.Equal(TimeSpan.FromHours(24), q51[1].End);
        Assert.Equal("21:00 - 24:00", q51[1].ToString());

        var q62 = Assert.Single(schedule.GetIntervalsForQueue("6.2"));
        Assert.Equal(new TimeSpan(22, 30, 0), q62.Start);
        Assert.Equal(TimeInterval.EndOfDay, q62.End);
        Assert.Equal("22:30 - 24:00", q62.ToString());
    }

    [Fact]
    public void ParseLatestSchedules_NewYearBoundary_ResolvesNextYearCorrectly()
    {
        string postHtml = """
            За розпорядженням НЕК «Укренерго» 1 січня з 00:00 до 24:00 будуть застосовані графіки погодинних відключень (ГПВ).<br/><br/>
            1.1 08:00 - 12:00
            """;

        string html = BuildTelegramHtml((2300, "2026-12-31T19:00:00+00:00", postHtml));

        var schedules = _parser.ParseLatestSchedulesByDate(html);
        Assert.True(schedules.ContainsKey(new DateOnly(2027, 1, 1)));
    }
}
