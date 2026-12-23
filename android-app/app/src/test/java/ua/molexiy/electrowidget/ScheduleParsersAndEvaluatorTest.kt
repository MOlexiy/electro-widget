package ua.molexiy.electrowidget

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import ua.molexiy.electrowidget.core.CherkasyTelegramParser
import ua.molexiy.electrowidget.core.CityAddressDisplayMode
import ua.molexiy.electrowidget.core.DailySchedule
import ua.molexiy.electrowidget.core.FactJsonScheduleParser
import ua.molexiy.electrowidget.core.KyivTime
import ua.molexiy.electrowidget.core.PowerIndicatorState
import ua.molexiy.electrowidget.core.RegionCatalog
import ua.molexiy.electrowidget.core.SavedLocationProfile
import ua.molexiy.electrowidget.core.ScheduleChangeSeverity
import ua.molexiy.electrowidget.core.ScheduleDiffCalculator
import ua.molexiy.electrowidget.core.ScheduleEvaluator
import ua.molexiy.electrowidget.core.TimeInterval
import ua.molexiy.electrowidget.core.YasnoPlannedOutagesParser
import ua.molexiy.electrowidget.worker.WidgetBoundaryScheduler
import java.time.LocalDate
import java.time.ZonedDateTime

class ScheduleParsersAndEvaluatorTest {

    @Test
    fun regionCatalog_containsAll23ProvidersWithUniqueIds() {
        assertEquals(23, RegionCatalog.all.size)
        assertEquals(23, RegionCatalog.all.map { it.id }.distinct().size)

        val kyivCity = RegionCatalog.getById(RegionCatalog.KYIV_CITY)
        assertEquals(60, kyivCity.availableQueues.size)
        assertTrue(kyivCity.yasnoAddress != null)

        val dniproDnem = RegionCatalog.getById(RegionCatalog.DNIPRO_DNEM)
        assertEquals(18, dniproDnem.availableQueues.size)
        assertTrue(dniproDnem.yasnoAddress?.hasCities == true)

        val chernivtsi = RegionCatalog.getById("chernivtsi")
        assertEquals(12, chernivtsi.availableQueues.size)
        assertEquals("1", chernivtsi.availableQueues.first())
        assertEquals("12", chernivtsi.availableQueues.last())
    }

    @Test
    fun factJsonParser_mergesHalfHourStatesAndHandlesIntegerQueues() {
        // 1765922400 -> 2025-12-17 00:00:00 Europe/Kyiv
        val json = """
            {
              "lastUpdated": "2025-12-17T08:00:00+02:00",
              "fact": {
                "data": {
                  "1765922400": {
                    "GPV5.1": {
                      "1": "yes",
                      "2": "yes",
                      "9": "second",
                      "10": "no",
                      "11": "no",
                      "12": "first",
                      "15": "msecond",
                      "16": "no",
                      "24": "no"
                    },
                    "GPV7": {
                      "1": "no",
                      "2": "first"
                    }
                  }
                }
              }
            }
        """.trimIndent()

        val parsed = FactJsonScheduleParser().parseSchedulesByDate(json)
        assertEquals(1, parsed.size)
        val day = parsed.values.first()

        val q51 = day.getIntervalsForQueue("5.1")
        assertEquals(
            listOf(
                TimeInterval(8 * 60 + 30, 11 * 60 + 30), // 08:30 - 11:30
                TimeInterval(14 * 60 + 30, 16 * 60),     // 14:30 - 16:00
                TimeInterval(23 * 60, 24 * 60)           // 23:00 - 24:00
            ),
            q51
        )

        val q7 = day.getIntervalsForQueue("7")
        assertEquals(listOf(TimeInterval(0, 90)), q7)
    }

    @Test
    fun yasnoParser_parsesScheduleAppliesAndEmergencyShutdown() {
        val json = """
            {
              "3.1": {
                "today": {
                  "date": "2025-12-17T00:00:00+02:00",
                  "status": "ScheduleApplies",
                  "slots": [
                    { "start": 0, "end": 180, "type": "NotPlanned" },
                    { "start": 180, "end": 390, "type": "Definite" },
                    { "start": 1200, "end": 1440, "type": "Definite" }
                  ]
                },
                "tomorrow": {
                  "date": "2025-12-18T00:00:00+02:00",
                  "status": "EmergencyShutdowns",
                  "slots": []
                },
                "updatedOn": "2025-12-17T07:15:00+02:00"
              }
            }
        """.trimIndent()

        val parsed = YasnoPlannedOutagesParser().parseSchedulesByDate(json)
        val today = parsed[LocalDate.of(2025, 12, 17)]!!
        val tomorrow = parsed[LocalDate.of(2025, 12, 18)]!!

        assertFalse(today.isEmergencyShutdown)
        assertEquals(
            listOf(TimeInterval(180, 390), TimeInterval(1200, 1440)),
            today.getIntervalsForQueue("3.1")
        )
        assertTrue(tomorrow.isEmergencyShutdown)
    }

    @Test
    fun cherkasyTelegramParser_ignoresGopAndTakesLatestUpdatePerDate() {
        val html = """
            <html><body>
              <div class="tgme_widget_message" data-post="pat_cherkasyoblenergo/100">
                <div class="tgme_widget_message_text">
                  Графік обмеження потужності (ГОП) для промисловості на 17 грудня: 1.1 08:00 - 12:00
                </div>
                <time datetime="2025-12-17T07:00:00+02:00"></time>
              </div>
              <div class="tgme_widget_message" data-post="pat_cherkasyoblenergo/101">
                <div class="tgme_widget_message_text">
                  ГПВ на 17 грудня<br/>
                  1.1 08:00 - 11:00, 14:30 - 17:00<br/>
                  3.1 12:30 - 16:00, 21:00 - 24:00
                </div>
                <time datetime="2025-12-17T08:00:00+02:00"></time>
              </div>
              <div class="tgme_widget_message" data-post="pat_cherkasyoblenergo/102">
                <div class="tgme_widget_message_text">
                  Оновлений ГПВ на 17 грудня<br/>
                  1.1 20:00 - 24:00
                </div>
                <time datetime="2025-12-17T18:00:00+02:00"></time>
              </div>
              <div class="tgme_widget_message" data-post="pat_cherkasyoblenergo/103">
                <div class="tgme_widget_message_text">
                  Години відсутності електропостачання на 18 грудня з 00:00 до 24:00<br/>
                  3.1 06:00 - 09:30
                </div>
                <time datetime="2025-12-17T19:00:00+02:00"></time>
              </div>
            </body></html>
        """.trimIndent()

        val parsed = CherkasyTelegramParser().parseLatestSchedulesByDate(html)
        val dec17 = parsed[LocalDate.of(2025, 12, 17)]!!
        val dec18 = parsed[LocalDate.of(2025, 12, 18)]!!

        assertEquals(102, dec17.postId)
        assertEquals(listOf(TimeInterval(20 * 60, 24 * 60)), dec17.getIntervalsForQueue("1.1"))
        // 3.1 absent in latest partial update for Dec 17 -> empty list (no stale intervals)
        assertTrue(dec17.getIntervalsForQueue("3.1").isEmpty())

        assertEquals(listOf(TimeInterval(6 * 60, 9 * 60 + 30)), dec18.getIntervalsForQueue("3.1"))
    }

    @Test
    fun evaluator_computesPowerOnSoonOffAndEndOfDay() {
        val date = LocalDate.of(2025, 12, 17)
        val schedule = DailySchedule(
            targetDateIso = date.toString(),
            publishedAtIso = "2025-12-17T08:00:00+02:00",
            queues = mapOf("5.1" to listOf(TimeInterval(10 * 60, 12 * 60)))
        )
        val map = mapOf(date to schedule)

        val on = ScheduleEvaluator.evaluate(ZonedDateTime.of(2025, 12, 17, 8, 30, 0, 0, KyivTime.ZONE), "5.1", map)
        assertEquals(PowerIndicatorState.POWER_ON, on.indicatorState)
        assertEquals("Світло є", on.headline)
        assertEquals("до 10:00 (1г 30хв)", on.subtitle)

        val soon = ScheduleEvaluator.evaluate(ZonedDateTime.of(2025, 12, 17, 9, 45, 0, 0, KyivTime.ZONE), "5.1", map)
        assertEquals(PowerIndicatorState.OUTAGE_SOON, soon.indicatorState)

        val off = ScheduleEvaluator.evaluate(ZonedDateTime.of(2025, 12, 17, 10, 30, 0, 0, KyivTime.ZONE), "5.1", map)
        assertEquals(PowerIndicatorState.POWER_OFF, off.indicatorState)
        assertEquals("Немає світла", off.headline)
        assertEquals("до 12:00 (1г 30хв)", off.subtitle)

        val after = ScheduleEvaluator.evaluate(ZonedDateTime.of(2025, 12, 17, 13, 0, 0, 0, KyivTime.ZONE), "5.1", map)
        assertEquals(PowerIndicatorState.POWER_ON, after.indicatorState)
        assertEquals("до кінця доби", after.subtitle)
    }

    @Test
    fun diffCalculator_detectsImprovedAndWorsened() {
        val prev = listOf(TimeInterval(8 * 60, 12 * 60))
        val improved = ScheduleDiffCalculator.calculate(
            "2025-12-17", "5.1", prev, listOf(TimeInterval(8 * 60, 10 * 60))
        )
        assertEquals(ScheduleChangeSeverity.IMPROVED, improved.severity)
        assertEquals(-120, improved.deltaMinutes)

        val worsened = ScheduleDiffCalculator.calculate(
            "2025-12-17", "5.1", prev, listOf(TimeInterval(8 * 60, 12 * 60), TimeInterval(18 * 60, 20 * 60))
        )
        assertEquals(ScheduleChangeSeverity.WORSENED, worsened.severity)
        assertEquals(120, worsened.deltaMinutes)
    }

    @Test
    fun savedLocationProfile_respectsCityAddressDisplayModes() {
        val base = SavedLocationProfile(
            id = "k1",
            providerId = RegionCatalog.KYIV_CITY,
            subQueue = "5.1",
            streetName = "вул. Хрещатик",
            houseName = "22"
        )
        assertEquals("Хрещатик 22 (5.1)", base.copy(addressDisplayMode = CityAddressDisplayMode.ADDRESS_AND_GROUP).shortAddressOrGroup)
        assertEquals("Київ 5.1", base.copy(addressDisplayMode = CityAddressDisplayMode.GROUP_ONLY).shortAddressOrGroup)
        assertEquals("Хрещатик 22", base.copy(addressDisplayMode = CityAddressDisplayMode.ADDRESS_ONLY).shortAddressOrGroup)
    }

    @Test
    fun widgetBoundaryScheduler_picksYellowWarningStartEndAndMidnight() {
        val date = LocalDate.of(2025, 12, 17)
        val schedule = DailySchedule(
            targetDateIso = date.toString(),
            publishedAtIso = "2025-12-17T08:00:00+02:00",
            queues = mapOf("5.1" to listOf(TimeInterval(10 * 60, 12 * 60))) // 10:00 - 12:00
        )

        // At 09:00:00 -> next transition is 09:30 (yellow warning, 30 min = 1_800_000 ms)
        val at9 = ZonedDateTime.of(2025, 12, 17, 9, 0, 0, 0, KyivTime.ZONE)
        assertEquals(30L * 60L * 1000L, WidgetBoundaryScheduler.computeDelayUntilNextBoundaryMs(at9, listOf("5.1" to schedule)))

        // At 09:40:00 -> next transition is 10:00 (red outage start, 20 min)
        val at940 = ZonedDateTime.of(2025, 12, 17, 9, 40, 0, 0, KyivTime.ZONE)
        assertEquals(20L * 60L * 1000L, WidgetBoundaryScheduler.computeDelayUntilNextBoundaryMs(at940, listOf("5.1" to schedule)))

        // At 11:15:00 -> next transition is 12:00 (green power restored, 45 min)
        val at1115 = ZonedDateTime.of(2025, 12, 17, 11, 15, 0, 0, KyivTime.ZONE)
        assertEquals(45L * 60L * 1000L, WidgetBoundaryScheduler.computeDelayUntilNextBoundaryMs(at1115, listOf("5.1" to schedule)))

        // At 23:50:00 -> next transition is 24:00 midnight rollover (10 min)
        val at2350 = ZonedDateTime.of(2025, 12, 17, 23, 50, 0, 0, KyivTime.ZONE)
        assertEquals(10L * 60L * 1000L, WidgetBoundaryScheduler.computeDelayUntilNextBoundaryMs(at2350, listOf("5.1" to schedule)))
    }
}
