package ua.molexiy.electrowidget.core

import java.time.LocalDate
import java.time.ZonedDateTime

object ScheduleEvaluator {
    fun evaluate(
        nowKyiv: ZonedDateTime,
        subQueue: String,
        schedulesByDate: Map<LocalDate, DailySchedule>
    ): PowerStatusSnapshot {
        val normQueue = SubQueueHelper.normalize(subQueue)
        val todayDate = nowKyiv.toLocalDate()
        val tomorrowDate = todayDate.plusDays(1)
        val minuteOfDay = nowKyiv.hour * 60 + nowKyiv.minute

        val todaySchedule = schedulesByDate[todayDate]
        val tomorrowSchedule = schedulesByDate[tomorrowDate]

        val rawToday = todaySchedule?.getIntervalsForQueue(normQueue).orEmpty()
        val rawTomorrow = tomorrowSchedule?.getIntervalsForQueue(normQueue).orEmpty()

        val todayViews = rawToday.map { interval ->
            val state = when {
                minuteOfDay >= interval.endMinutes -> IntervalProgressState.PAST
                interval.containsMinute(minuteOfDay) -> IntervalProgressState.CURRENT
                else -> IntervalProgressState.FUTURE
            }
            ScheduleIntervalView(interval, state)
        }

        val tomorrowViews = rawTomorrow.map { ScheduleIntervalView(it, IntervalProgressState.FUTURE) }

        if (todaySchedule == null) {
            return PowerStatusSnapshot(
                subQueue = normQueue,
                indicatorState = PowerIndicatorState.UNKNOWN,
                headline = "Немає даних",
                subtitle = "очікування графіка",
                todayIntervals = emptyList(),
                tomorrowIntervals = tomorrowViews,
                hasTodaySchedule = false,
                hasTomorrowSchedule = tomorrowSchedule != null,
                isEmergencyShutdown = false,
                publishedAtIso = tomorrowSchedule?.publishedAtIso,
                tomorrowPublishedAtIso = tomorrowSchedule?.publishedAtIso
            )
        }

        if (todaySchedule.isEmergencyShutdown) {
            return PowerStatusSnapshot(
                subQueue = normQueue,
                indicatorState = PowerIndicatorState.OUTAGE_SOON,
                headline = "Екстрені",
                subtitle = "графіки не діють",
                todayIntervals = todayViews,
                tomorrowIntervals = tomorrowViews,
                hasTodaySchedule = true,
                hasTomorrowSchedule = tomorrowSchedule != null,
                isEmergencyShutdown = true,
                publishedAtIso = todaySchedule.publishedAtIso,
                tomorrowPublishedAtIso = tomorrowSchedule?.publishedAtIso
            )
        }

        val currentOff = todayViews.firstOrNull { it.state == IntervalProgressState.CURRENT }
        if (currentOff != null) {
            val endMin = currentOff.interval.endMinutes
            val remaining = (endMin - minuteOfDay).coerceAtLeast(1)
            val subtitle = if (endMin >= TimeInterval.END_OF_DAY_MINUTES) {
                "до кінця доби (${formatCountdown(remaining)})"
            } else {
                "до ${TimeInterval.formatMinutes(endMin)} (${formatCountdown(remaining)})"
            }
            return PowerStatusSnapshot(
                subQueue = normQueue,
                indicatorState = PowerIndicatorState.POWER_OFF,
                headline = "Немає світла",
                subtitle = subtitle,
                todayIntervals = todayViews,
                tomorrowIntervals = tomorrowViews,
                hasTodaySchedule = true,
                hasTomorrowSchedule = tomorrowSchedule != null,
                isEmergencyShutdown = false,
                publishedAtIso = todaySchedule.publishedAtIso,
                tomorrowPublishedAtIso = tomorrowSchedule?.publishedAtIso
            )
        }

        val nextOff = todayViews.firstOrNull { it.state == IntervalProgressState.FUTURE }
        if (nextOff != null) {
            val untilOff = (nextOff.interval.startMinutes - minuteOfDay).coerceAtLeast(1)
            val indicator = if (untilOff <= 30) PowerIndicatorState.OUTAGE_SOON else PowerIndicatorState.POWER_ON
            val subtitle = "до ${TimeInterval.formatMinutes(nextOff.interval.startMinutes)} (${formatCountdown(untilOff)})"
            return PowerStatusSnapshot(
                subQueue = normQueue,
                indicatorState = indicator,
                headline = "Світло є",
                subtitle = subtitle,
                todayIntervals = todayViews,
                tomorrowIntervals = tomorrowViews,
                hasTodaySchedule = true,
                hasTomorrowSchedule = tomorrowSchedule != null,
                isEmergencyShutdown = false,
                publishedAtIso = todaySchedule.publishedAtIso,
                tomorrowPublishedAtIso = tomorrowSchedule?.publishedAtIso
            )
        }

        return PowerStatusSnapshot(
            subQueue = normQueue,
            indicatorState = PowerIndicatorState.POWER_ON,
            headline = "Світло є",
            subtitle = "до кінця доби",
            todayIntervals = todayViews,
            tomorrowIntervals = tomorrowViews,
            hasTodaySchedule = true,
            hasTomorrowSchedule = tomorrowSchedule != null,
            isEmergencyShutdown = false,
            publishedAtIso = todaySchedule.publishedAtIso,
            tomorrowPublishedAtIso = tomorrowSchedule?.publishedAtIso
        )
    }

    fun formatCountdown(totalMinutes: Int): String {
        val h = totalMinutes / 60
        val m = totalMinutes % 60
        return when {
            h > 0 && m > 0 -> "${h}г ${m}хв"
            h > 0 -> "${h}г"
            else -> "${m}хв"
        }
    }
}

object ScheduleDiffCalculator {
    fun calculate(
        targetDateIso: String,
        subQueue: String,
        previousIntervals: List<TimeInterval>,
        newIntervals: List<TimeInterval>
    ): ScheduleDiffResult {
        val prevMerged = TimeInterval.mergeAdjacentOrOverlapping(previousIntervals)
        val newMerged = TimeInterval.mergeAdjacentOrOverlapping(newIntervals)

        val prevSet = prevMerged.toSet()
        val newSet = newMerged.toSet()

        val added = newMerged.filter { it !in prevSet }
        val removed = prevMerged.filter { it !in newSet }

        val prevTotal = prevMerged.sumOf { it.durationMinutes }
        val newTotal = newMerged.sumOf { it.durationMinutes }
        val delta = newTotal - prevTotal

        val severity = when {
            added.isEmpty() && removed.isEmpty() -> ScheduleChangeSeverity.NONE
            delta < 0 -> ScheduleChangeSeverity.IMPROVED
            delta > 0 -> ScheduleChangeSeverity.WORSENED
            else -> ScheduleChangeSeverity.SHIFTED
        }

        return ScheduleDiffResult(
            targetDateIso = targetDateIso,
            subQueue = subQueue,
            deltaMinutes = delta,
            addedIntervals = added,
            removedIntervals = removed,
            severity = severity
        )
    }
}
