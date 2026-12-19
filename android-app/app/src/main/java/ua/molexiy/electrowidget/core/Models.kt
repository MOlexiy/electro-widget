package ua.molexiy.electrowidget.core

import kotlinx.serialization.Serializable
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZonedDateTime

object KyivTime {
    val ZONE: ZoneId = ZoneId.of("Europe/Kyiv")

    fun now(): ZonedDateTime = ZonedDateTime.now(ZONE)

    fun toLocalDate(unixSeconds: Long): LocalDate =
        Instant.ofEpochSecond(unixSeconds).atZone(ZONE).toLocalDate()
}

object SubQueueHelper {
    val STANDARD_12: List<String> = listOf(
        "1.1", "1.2",
        "2.1", "2.2",
        "3.1", "3.2",
        "4.1", "4.2",
        "5.1", "5.2",
        "6.1", "6.2"
    )

    val INTEGER_12: List<String> = (1..12).map { it.toString() }
    val DNIPRO_DNEM_18: List<String> = (1..18).map { "$it.1" }
    val KYIV_CITY_60: List<String> = (1..60).map { "$it.1" }

    private val STANDARD_SET = STANDARD_12.toSet()
    private val ANY_QUEUE_REGEX = Regex("^(?:[1-9]\\d?)\\.(?:[1-9])$")
    private val INT_QUEUE_REGEX = Regex("^(?:[1-9]|1[0-2])$")

    fun normalize(raw: String): String {
        val trimmed = raw.trim()
        return if (trimmed.startsWith("GPV", ignoreCase = true)) {
            trimmed.substring(3).trim()
        } else {
            trimmed
        }
    }

    fun isValid(raw: String?): Boolean {
        if (raw.isNullOrBlank()) return false
        val n = normalize(raw)
        return n in STANDARD_SET || ANY_QUEUE_REGEX.matches(n) || INT_QUEUE_REGEX.matches(n)
    }

    fun isValidStandard(raw: String?): Boolean =
        !raw.isNullOrBlank() && normalize(raw) in STANDARD_SET
}

@Serializable
data class TimeInterval(
    val startMinutes: Int,
    val endMinutes: Int
) : Comparable<TimeInterval> {
    val durationMinutes: Int get() = (endMinutes - startMinutes).coerceAtLeast(0)

    fun containsMinute(minuteOfDay: Int): Boolean =
        minuteOfDay in startMinutes until endMinutes

    fun format(): String = "${formatMinutes(startMinutes)} - ${formatMinutes(endMinutes)}"

    override fun compareTo(other: TimeInterval): Int {
        val s = startMinutes.compareTo(other.startMinutes)
        return if (s != 0) s else endMinutes.compareTo(other.endMinutes)
    }

    companion object {
        const val END_OF_DAY_MINUTES = 1440

        fun formatMinutes(minutes: Int): String {
            if (minutes >= END_OF_DAY_MINUTES) return "24:00"
            val clamped = minutes.coerceIn(0, END_OF_DAY_MINUTES)
            val h = clamped / 60
            val m = clamped % 60
            return "%02d:%02d".format(h, m)
        }

        fun parseTime(raw: String): Int? {
            val parts = raw.trim().split(":")
            if (parts.size != 2) return null
            val h = parts[0].toIntOrNull() ?: return null
            val m = parts[1].toIntOrNull() ?: return null
            if (h == 24 && m == 0) return END_OF_DAY_MINUTES
            if (h !in 0..23 || m !in 0..59) return null
            return h * 60 + m
        }

        fun tryParse(startStr: String, endStr: String): TimeInterval? {
            val s = parseTime(startStr) ?: return null
            val e = parseTime(endStr) ?: return null
            if (e <= s || e > END_OF_DAY_MINUTES) return null
            return TimeInterval(s, e)
        }

        fun mergeAdjacentOrOverlapping(intervals: List<TimeInterval>): List<TimeInterval> {
            if (intervals.size <= 1) return intervals.sorted()
            val sorted = intervals.sorted()
            val merged = mutableListOf<TimeInterval>()
            var current = sorted.first()
            for (i in 1 until sorted.size) {
                val next = sorted[i]
                if (next.startMinutes <= current.endMinutes) {
                    current = TimeInterval(current.startMinutes, maxOf(current.endMinutes, next.endMinutes))
                } else {
                    merged.add(current)
                    current = next
                }
            }
            merged.add(current)
            return merged
        }
    }
}

@Serializable
data class DailySchedule(
    val targetDateIso: String,
    val publishedAtIso: String,
    val queues: Map<String, List<TimeInterval>>,
    val postId: Int? = null,
    val isEmergencyShutdown: Boolean = false
) {
    fun targetDate(): LocalDate = LocalDate.parse(targetDateIso)

    fun getIntervalsForQueue(subQueue: String): List<TimeInterval> =
        queues[SubQueueHelper.normalize(subQueue)] ?: emptyList()
}

enum class PowerIndicatorState {
    POWER_ON,
    OUTAGE_SOON,
    POWER_OFF,
    UNKNOWN
}

enum class IntervalProgressState {
    PAST,
    CURRENT,
    FUTURE
}

data class ScheduleIntervalView(
    val interval: TimeInterval,
    val state: IntervalProgressState
)

data class PowerStatusSnapshot(
    val subQueue: String,
    val indicatorState: PowerIndicatorState,
    val headline: String,
    val subtitle: String,
    val todayIntervals: List<ScheduleIntervalView>,
    val tomorrowIntervals: List<ScheduleIntervalView>,
    val hasTodaySchedule: Boolean,
    val hasTomorrowSchedule: Boolean,
    val isEmergencyShutdown: Boolean,
    val publishedAtIso: String?,
    val tomorrowPublishedAtIso: String?
)

@Serializable
enum class CityAddressDisplayMode {
    ADDRESS_AND_GROUP,
    GROUP_ONLY,
    ADDRESS_ONLY
}

@Serializable
data class AddressLookupItem(
    val id: Int,
    val value: String
)

@Serializable
data class ResolvedAddressGroup(
    val group: Int,
    val subgroup: Int
) {
    val queueCode: String get() = "$group.$subgroup"
}

@Serializable
data class SavedLocationProfile(
    val id: String,
    val customLabel: String? = null,
    val providerId: String,
    val subQueue: String,
    val cityId: Int? = null,
    val cityName: String? = null,
    val streetId: Int? = null,
    val streetName: String? = null,
    val houseId: Int? = null,
    val houseName: String? = null,
    val isPrimary: Boolean = false,
    val addressDisplayMode: CityAddressDisplayMode = CityAddressDisplayMode.ADDRESS_AND_GROUP
) {
    val region: RegionDefinition get() = RegionCatalog.getById(providerId)

    val isCityAddress: Boolean
        get() = region.yasnoAddress != null && !streetName.isNullOrBlank() && !houseName.isNullOrBlank()

    val shortAddressOrGroup: String
        get() {
            if (!isCityAddress) return "${region.shortBadgePrefix} $subQueue"
            return when (addressDisplayMode) {
                CityAddressDisplayMode.GROUP_ONLY -> "${region.shortBadgePrefix} $subQueue"
                CityAddressDisplayMode.ADDRESS_ONLY -> ShortAddressFormatter.formatCompact(streetName!!, houseName!!)
                CityAddressDisplayMode.ADDRESS_AND_GROUP -> "${ShortAddressFormatter.formatCompact(streetName!!, houseName!!)} ($subQueue)"
            }
        }

    val chipTitle: String
        get() = if (!customLabel.isNullOrBlank()) customLabel.trim() else shortAddressOrGroup

    val headerTitle: String
        get() {
            val details = if (isCityAddress) {
                val full = ShortAddressFormatter.formatFull(streetName!!, houseName!!, cityName)
                when (addressDisplayMode) {
                    CityAddressDisplayMode.GROUP_ONLY -> "${region.queueUnitSingular} $subQueue"
                    CityAddressDisplayMode.ADDRESS_ONLY -> full
                    CityAddressDisplayMode.ADDRESS_AND_GROUP -> "$full (${region.queueUnitShort} $subQueue)"
                }
            } else {
                "${region.queueUnitSingular} $subQueue"
            }
            return if (!customLabel.isNullOrBlank()) "${customLabel.trim()} • $details" else details
        }

    val menuTitle: String
        get() {
            val details = if (isCityAddress) {
                when (addressDisplayMode) {
                    CityAddressDisplayMode.GROUP_ONLY -> "${region.menuRegionLabel}, ${region.queueUnitShort} $subQueue"
                    CityAddressDisplayMode.ADDRESS_ONLY -> ShortAddressFormatter.formatCompact(streetName!!, houseName!!)
                    CityAddressDisplayMode.ADDRESS_AND_GROUP -> "${ShortAddressFormatter.formatCompact(streetName!!, houseName!!)} (${region.queueUnitShort} $subQueue)"
                }
            } else {
                "${region.menuRegionLabel}, ${region.queueUnitShort} $subQueue"
            }
            return if (!customLabel.isNullOrBlank()) "${customLabel.trim()} — $details" else details
        }
}

object ShortAddressFormatter {
    private val LEADING_PREFIX = Regex(
        "^(?:вул\\.|вулиця|пр-т\\.?|просп\\.|проспект|бульв\\.|б-р\\.?|бульвар|пров\\.|провулок|пл\\.|площа|шосе|наб\\.|набережна|узвіз|алея|тупик)\\s+",
        RegexOption.IGNORE_CASE
    )

    fun formatCompact(streetName: String, houseName: String): String {
        var clean = LEADING_PREFIX.replace(streetName.trim(), "").trim()
        if (clean.isEmpty()) clean = streetName.trim()
        if (clean.length > 18) clean = clean.take(17).trimEnd() + "…"
        val h = houseName.trim()
        return if (h.isEmpty()) clean else "$clean $h"
    }

    fun formatFull(streetName: String, houseName: String, cityName: String? = null): String {
        val s = streetName.trim()
        val h = houseName.trim()
        val stHouse = when {
            h.isEmpty() -> s
            s.isEmpty() -> h
            else -> "$s, $h"
        }
        val c = cityName?.trim().orEmpty()
        return if (c.isEmpty()) stHouse else "$c, $stHouse"
    }
}

enum class ScheduleChangeSeverity {
    NONE,
    IMPROVED,
    WORSENED,
    SHIFTED
}

data class ScheduleDiffResult(
    val targetDateIso: String,
    val subQueue: String,
    val deltaMinutes: Int,
    val addedIntervals: List<TimeInterval>,
    val removedIntervals: List<TimeInterval>,
    val severity: ScheduleChangeSeverity
) {
    val hasChanges: Boolean get() = severity != ScheduleChangeSeverity.NONE

    fun formatHeadline(): String = when (severity) {
        ScheduleChangeSeverity.IMPROVED -> "Графік покращився (-${formatDuration(-deltaMinutes)} без світла)"
        ScheduleChangeSeverity.WORSENED -> "Додано відключення (+${formatDuration(deltaMinutes)} без світла)"
        ScheduleChangeSeverity.SHIFTED -> "Графік змінено (зсунуто години)"
        ScheduleChangeSeverity.NONE -> ""
    }

    fun formatDetails(): String {
        val parts = mutableListOf<String>()
        if (removedIntervals.isNotEmpty()) {
            parts.add("Скасовано: ${removedIntervals.joinToString(", ") { it.format() }}")
        }
        if (addedIntervals.isNotEmpty()) {
            parts.add("Додано: ${addedIntervals.joinToString(", ") { it.format() }}")
        }
        return parts.joinToString(" • ")
    }

    companion object {
        fun formatDuration(totalMinutes: Int): String {
            val h = totalMinutes / 60
            val m = totalMinutes % 60
            return when {
                h > 0 && m > 0 -> "${h}г ${m}хв"
                h > 0 -> "$h год"
                else -> "$m хв"
            }
        }
    }
}
