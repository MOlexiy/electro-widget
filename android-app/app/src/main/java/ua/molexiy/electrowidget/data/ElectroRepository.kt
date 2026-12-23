package ua.molexiy.electrowidget.data

import android.content.Context
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import ua.molexiy.electrowidget.core.DailySchedule
import ua.molexiy.electrowidget.core.KyivTime
import ua.molexiy.electrowidget.core.RegionCatalog
import ua.molexiy.electrowidget.core.ScheduleDiffCalculator
import ua.molexiy.electrowidget.core.ScheduleFetcher
import ua.molexiy.electrowidget.widget.ElectroGlanceWidget
import ua.molexiy.electrowidget.worker.NotificationHelper
import ua.molexiy.electrowidget.worker.WidgetBoundaryScheduler

class ElectroRepository(
    private val context: Context,
    val preferences: AppPreferences = AppPreferences(context),
    private val fetcher: ScheduleFetcher = ScheduleFetcher()
) {
    suspend fun refreshAll(notifyOnChanges: Boolean = true): AppPersistedState {
        val currentState = preferences.getState()
        val providerIds = currentState.savedLocations
            .map { RegionCatalog.normalizeId(it.providerId) }
            .distinct()

        val fetchedByProvider = mutableMapOf<String, List<DailySchedule>>()
        var lastError: String? = null

        coroutineScope {
            val jobs = providerIds.map { providerId ->
                async {
                    val region = RegionCatalog.getById(providerId)
                    providerId to runCatching { fetcher.fetchSchedules(region) }
                }
            }
            for ((providerId, result) in jobs.awaitAll()) {
                result.onSuccess { map ->
                    if (map.isNotEmpty()) {
                        fetchedByProvider[providerId] = map.values.sortedBy { it.targetDateIso }
                    }
                }.onFailure { err ->
                    lastError = err.message ?: "Помилка завантаження графіка"
                }
            }
        }

        val todayDate = KyivTime.now().toLocalDate()
        val todayIso = todayDate.toString()
        val activeProviderSet = providerIds.toSet()

        // Prune removed providers and past days so DataStore never accumulates stale schedules
        val updatedCache = currentState.cachedSchedulesByProvider
            .filterKeys { it in activeProviderSet }
            .mapValues { (_, list) -> list.filter { it.targetDateIso >= todayIso } }
            .toMutableMap()
        fetchedByProvider.forEach { (pid, list) ->
            updatedCache[pid] = list.filter { it.targetDateIso >= todayIso }
        }

        val updatedDiffs = currentState.diffsByLocationId
            .filterValues { it.targetDateIso == todayIso }
            .toMutableMap()

        for (location in currentState.savedLocations) {
            val pid = RegionCatalog.normalizeId(location.providerId)
            val newList = fetchedByProvider[pid] ?: continue
            val oldToday = currentState.cachedSchedulesByProvider[pid]
                ?.firstOrNull { it.targetDateIso == todayIso }
            val newToday = newList.firstOrNull { it.targetDateIso == todayIso }

            if (oldToday != null && newToday != null && !newToday.isEmergencyShutdown) {
                val diff = ScheduleDiffCalculator.calculate(
                    targetDateIso = todayIso,
                    subQueue = location.subQueue,
                    previousIntervals = oldToday.getIntervalsForQueue(location.subQueue),
                    newIntervals = newToday.getIntervalsForQueue(location.subQueue)
                )
                if (diff.hasChanges) {
                    updatedDiffs[location.id] = StoredDiff.from(location.id, diff)
                    if (notifyOnChanges && currentState.notificationsEnabled) {
                        NotificationHelper.notifyScheduleChanged(context, location, diff)
                    }
                }
            }
        }

        val finalState = preferences.updateState { latest ->
            latest.copy(
                cachedSchedulesByProvider = updatedCache,
                lastSyncEpochMs = if (fetchedByProvider.isNotEmpty()) System.currentTimeMillis() else latest.lastSyncEpochMs,
                lastError = if (fetchedByProvider.size == providerIds.size) null else lastError,
                diffsByLocationId = updatedDiffs
            )
        }

        ElectroGlanceWidget.updateAllWidgets(context)
        WidgetBoundaryScheduler.scheduleNextBoundary(context, finalState)
        return finalState
    }
}
