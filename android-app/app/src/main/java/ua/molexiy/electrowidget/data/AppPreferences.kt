package ua.molexiy.electrowidget.data

import android.content.Context
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map
import kotlinx.serialization.Serializable
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import ua.molexiy.electrowidget.core.DailySchedule
import ua.molexiy.electrowidget.core.RegionCatalog
import ua.molexiy.electrowidget.core.SavedLocationProfile
import ua.molexiy.electrowidget.core.ScheduleChangeSeverity
import ua.molexiy.electrowidget.core.ScheduleDiffResult
import java.time.LocalDate
import java.util.UUID

private val Context.electroDataStore by preferencesDataStore(name = "electro_widget_prefs")

@Serializable
data class StoredDiff(
    val locationId: String,
    val targetDateIso: String,
    val severity: String,
    val headline: String,
    val details: String
) {
    fun toSeverity(): ScheduleChangeSeverity =
        runCatching { ScheduleChangeSeverity.valueOf(severity) }.getOrDefault(ScheduleChangeSeverity.NONE)

    companion object {
        fun from(locationId: String, diff: ScheduleDiffResult): StoredDiff = StoredDiff(
            locationId = locationId,
            targetDateIso = diff.targetDateIso,
            severity = diff.severity.name,
            headline = diff.formatHeadline(),
            details = diff.formatDetails()
        )
    }
}

@Serializable
data class AppPersistedState(
    val savedLocations: List<SavedLocationProfile> = listOf(defaultPrimaryLocation()),
    val activeLocationId: String = DEFAULT_PRIMARY_ID,
    val notificationsEnabled: Boolean = true,
    val showOnlyRemainingToday: Boolean = false,
    val cachedSchedulesByProvider: Map<String, List<DailySchedule>> = emptyMap(),
    val lastSyncEpochMs: Long? = null,
    val lastError: String? = null,
    val diffsByLocationId: Map<String, StoredDiff> = emptyMap()
) {
    val activeLocation: SavedLocationProfile
        get() = savedLocations.firstOrNull { it.id == activeLocationId }
            ?: savedLocations.firstOrNull { it.isPrimary }
            ?: savedLocations.firstOrNull()
            ?: defaultPrimaryLocation()

    fun schedulesMapFor(providerId: String): Map<LocalDate, DailySchedule> {
        val list = cachedSchedulesByProvider[RegionCatalog.normalizeId(providerId)].orEmpty()
        return list.associateBy { it.targetDate() }
    }

    companion object {
        const val DEFAULT_PRIMARY_ID = "primary-kyiv-region"

        fun defaultPrimaryLocation(): SavedLocationProfile = SavedLocationProfile(
            id = DEFAULT_PRIMARY_ID,
            customLabel = "Дім",
            providerId = RegionCatalog.KYIV_REGION,
            subQueue = "5.1",
            isPrimary = true
        )
    }
}

class AppPreferences(private val context: Context) {
    private val json = Json {
        ignoreUnknownKeys = true
        encodeDefaults = true
    }

    private val stateKey = stringPreferencesKey("app_state_v1")

    val stateFlow: Flow<AppPersistedState> = context.electroDataStore.data.map { prefs ->
        decode(prefs[stateKey])
    }

    suspend fun getState(): AppPersistedState = stateFlow.first()

    suspend fun updateState(transform: (AppPersistedState) -> AppPersistedState): AppPersistedState {
        var result = AppPersistedState()
        context.electroDataStore.edit { prefs ->
            val current = decode(prefs[stateKey])
            val normalized = normalizeState(transform(current))
            prefs[stateKey] = json.encodeToString(normalized)
            result = normalized
        }
        return result
    }

    suspend fun activateLocation(locationId: String): AppPersistedState = updateState { state ->
        if (state.savedLocations.any { it.id == locationId }) {
            state.copy(activeLocationId = locationId)
        } else {
            state
        }
    }

    suspend fun upsertLocation(profile: SavedLocationProfile, activateIfNew: Boolean = false): AppPersistedState =
        updateState { state ->
            val normalizedId = profile.id.ifBlank { UUID.randomUUID().toString() }
            val existingIndex = state.savedLocations.indexOfFirst { it.id == normalizedId }
            val updatedList = state.savedLocations.toMutableList()

            if (existingIndex >= 0) {
                val existing = updatedList[existingIndex]
                // Preserve isPrimary flag when editing a location so editing a secondary never steals primary
                updatedList[existingIndex] = profile.copy(
                    id = normalizedId,
                    isPrimary = existing.isPrimary
                )
                state.copy(savedLocations = updatedList)
            } else {
                val newItem = profile.copy(
                    id = normalizedId,
                    isPrimary = updatedList.isEmpty()
                )
                updatedList.add(newItem)
                state.copy(
                    savedLocations = updatedList,
                    activeLocationId = if (activateIfNew || updatedList.size == 1) newItem.id else state.activeLocationId
                )
            }
        }

    suspend fun setPrimaryLocation(locationId: String): AppPersistedState = updateState { state ->
        if (state.savedLocations.none { it.id == locationId }) return@updateState state
        val updated = state.savedLocations.map { it.copy(isPrimary = it.id == locationId) }
        state.copy(savedLocations = updated, activeLocationId = locationId)
    }

    suspend fun removeLocation(locationId: String): AppPersistedState = updateState { state ->
        if (state.savedLocations.size <= 1) return@updateState state
        val remaining = state.savedLocations.filterNot { it.id == locationId }
        val ensuredPrimary = if (remaining.none { it.isPrimary }) {
            remaining.mapIndexed { idx, item -> item.copy(isPrimary = idx == 0) }
        } else {
            remaining
        }
        val nextActive = if (state.activeLocationId == locationId) {
            ensuredPrimary.firstOrNull { it.isPrimary }?.id ?: ensuredPrimary.first().id
        } else {
            state.activeLocationId
        }
        state.copy(
            savedLocations = ensuredPrimary,
            activeLocationId = nextActive,
            diffsByLocationId = state.diffsByLocationId - locationId
        )
    }

    suspend fun setNotificationsEnabled(enabled: Boolean): AppPersistedState = updateState {
        it.copy(notificationsEnabled = enabled)
    }

    suspend fun setShowOnlyRemainingToday(onlyRemaining: Boolean): AppPersistedState = updateState {
        it.copy(showOnlyRemainingToday = onlyRemaining)
    }

    suspend fun dismissDiff(locationId: String): AppPersistedState = updateState {
        it.copy(diffsByLocationId = it.diffsByLocationId - locationId)
    }

    private fun decode(raw: String?): AppPersistedState {
        if (raw.isNullOrBlank()) return normalizeState(AppPersistedState())
        return runCatching {
            normalizeState(json.decodeFromString<AppPersistedState>(raw))
        }.getOrElse {
            normalizeState(AppPersistedState())
        }
    }

    private fun normalizeState(state: AppPersistedState): AppPersistedState {
        val list = if (state.savedLocations.isEmpty()) {
            listOf(AppPersistedState.defaultPrimaryLocation())
        } else {
            state.savedLocations
        }
        val hasPrimary = list.any { it.isPrimary }
        val withPrimary = if (hasPrimary) list else list.mapIndexed { i, item -> item.copy(isPrimary = i == 0) }
        val activeId = if (withPrimary.any { it.id == state.activeLocationId }) {
            state.activeLocationId
        } else {
            withPrimary.firstOrNull { it.isPrimary }?.id ?: withPrimary.first().id
        }
        return state.copy(savedLocations = withPrimary, activeLocationId = activeId)
    }
}
