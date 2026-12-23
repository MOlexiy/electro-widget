package ua.molexiy.electrowidget.worker

import android.app.AlarmManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.SystemClock
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import ua.molexiy.electrowidget.core.DailySchedule
import ua.molexiy.electrowidget.core.KyivTime
import ua.molexiy.electrowidget.core.SubQueueHelper
import ua.molexiy.electrowidget.core.TimeInterval
import ua.molexiy.electrowidget.data.AppPersistedState
import ua.molexiy.electrowidget.data.AppPreferences
import ua.molexiy.electrowidget.widget.ElectroGlanceWidget
import java.time.LocalDate
import java.time.ZonedDateTime

object WidgetBoundaryScheduler {
    const val ACTION_BOUNDARY_TICK = "ua.molexiy.electrowidget.ACTION_WIDGET_BOUNDARY_TICK"
    private const val REQUEST_CODE = 3104

    /**
     * Computes the number of milliseconds until the next status transition across all saved locations
     * (30-min yellow warning, outage start, outage end, or midnight rollover).
     */
    fun computeDelayUntilNextBoundaryMs(
        nowKyiv: ZonedDateTime,
        queuesWithTodaySchedules: List<Pair<String, DailySchedule?>>
    ): Long {
        val currentMinuteOfDay = nowKyiv.hour * 60 + nowKyiv.minute
        var earliestMinute = TimeInterval.END_OF_DAY_MINUTES // midnight rollover fallback

        for ((rawQueue, todaySchedule) in queuesWithTodaySchedules) {
            if (todaySchedule == null || todaySchedule.isEmergencyShutdown) continue
            val intervals = todaySchedule.getIntervalsForQueue(SubQueueHelper.normalize(rawQueue))
            for (interval in intervals) {
                val warnMinute = interval.startMinutes - 30
                if (warnMinute > currentMinuteOfDay && warnMinute < earliestMinute) {
                    earliestMinute = warnMinute
                }
                if (interval.startMinutes > currentMinuteOfDay && interval.startMinutes < earliestMinute) {
                    earliestMinute = interval.startMinutes
                }
                if (interval.endMinutes > currentMinuteOfDay && interval.endMinutes < earliestMinute) {
                    earliestMinute = interval.endMinutes
                }
            }
        }

        val minutesAhead = (earliestMinute - currentMinuteOfDay).coerceAtLeast(1)
        val secondsIntoCurrentMinute = nowKyiv.second
        val delaySeconds = (minutesAhead * 60L - secondsIntoCurrentMinute).coerceAtLeast(15L)
        return delaySeconds * 1000L
    }

    fun scheduleNextBoundary(context: Context, state: AppPersistedState) {
        runCatching {
            val now = KyivTime.now()
            val todayDate: LocalDate = now.toLocalDate()
            val pairs = state.savedLocations.map { loc ->
                loc.subQueue to state.schedulesMapFor(loc.providerId)[todayDate]
            }
            val delayMs = computeDelayUntilNextBoundaryMs(now, pairs)

            val alarmManager = context.getSystemService(Context.ALARM_SERVICE) as? AlarmManager ?: return
            val intent = Intent(context, WidgetBoundaryReceiver::class.java).apply {
                action = ACTION_BOUNDARY_TICK
            }
            val pendingIntent = PendingIntent.getBroadcast(
                context,
                REQUEST_CODE,
                intent,
                PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
            )

            // Non-waking ELAPSED_REALTIME window: zero battery drain while device sleeps,
            // fires promptly when device is awake right on status transitions.
            val triggerAtElapsed = SystemClock.elapsedRealtime() + delayMs
            alarmManager.setWindow(
                AlarmManager.ELAPSED_REALTIME,
                triggerAtElapsed,
                45_000L,
                pendingIntent
            )
        }
    }
}

class WidgetBoundaryReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent?) {
        val pendingResult = goAsync()
        CoroutineScope(Dispatchers.IO).launch {
            try {
                val action = intent?.action.orEmpty()
                if (action == Intent.ACTION_BOOT_COMPLETED || action == Intent.ACTION_MY_PACKAGE_REPLACED) {
                    ScheduleSyncWorker.schedulePeriodicSync(context)
                }
                val state = AppPreferences(context).getState()
                ElectroGlanceWidget.updateAllWidgets(context)
                WidgetBoundaryScheduler.scheduleNextBoundary(context, state)
            } finally {
                pendingResult.finish()
            }
        }
    }
}
