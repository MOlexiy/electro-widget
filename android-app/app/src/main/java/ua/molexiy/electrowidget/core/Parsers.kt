package ua.molexiy.electrowidget.core

import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.intOrNull
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.jsoup.Jsoup
import org.jsoup.nodes.Element
import org.jsoup.nodes.Node
import org.jsoup.nodes.TextNode
import java.time.Instant
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.OffsetDateTime
import java.time.Year
import java.time.format.DateTimeFormatter

private val sharedJson = Json { ignoreUnknownKeys = true }

class FactJsonScheduleParser(private val includePossibleOutages: Boolean = true) {
    private val kyivUpdateFormatter = DateTimeFormatter.ofPattern("dd.MM.yyyy HH:mm")

    fun parseSchedulesByDate(jsonStr: String): Map<LocalDate, DailySchedule> {
        if (jsonStr.isBlank()) return emptyMap()
        val root = runCatching { sharedJson.parseToJsonElement(jsonStr).jsonObject }.getOrNull()
            ?: return emptyMap()
        val factObj = root["fact"] as? JsonObject ?: return emptyMap()
        val dataObj = factObj["data"] as? JsonObject ?: return emptyMap()

        val publishedAtIso = resolvePublishedAt(root, factObj)
        val result = linkedMapOf<LocalDate, DailySchedule>()

        for ((dateKey, dayEl) in dataObj) {
            val unixSec = dateKey.toLongOrNull() ?: continue
            val dayObj = dayEl as? JsonObject ?: continue
            val targetDate = KyivTime.toLocalDate(unixSec)
            val queues = linkedMapOf<String, List<TimeInterval>>()

            for ((queueKey, hoursEl) in dayObj) {
                val normQueue = SubQueueHelper.normalize(queueKey)
                if (!SubQueueHelper.isValid(normQueue)) continue
                val hoursObj = hoursEl as? JsonObject ?: continue
                queues[normQueue] = parseHoursObject(hoursObj)
            }

            result[targetDate] = DailySchedule(
                targetDateIso = targetDate.toString(),
                publishedAtIso = publishedAtIso,
                queues = queues
            )
        }

        return result
    }

    private fun parseHoursObject(hoursObj: JsonObject): List<TimeInterval> {
        val halfHourOff = BooleanArray(48)
        for ((hourKey, stateEl) in hoursObj) {
            val hour = hourKey.toIntOrNull() ?: continue
            if (hour !in 1..24) continue
            val raw = runCatching { stateEl.jsonPrimitive.content }.getOrNull()?.trim()?.lowercase() ?: continue
            val (firstOff, secondOff) = when (raw) {
                "yes" -> false to false
                "no" -> true to true
                "first" -> true to false
                "second" -> false to true
                "maybe" -> includePossibleOutages to includePossibleOutages
                "mfirst" -> includePossibleOutages to false
                "msecond" -> false to includePossibleOutages
                else -> false to false
            }
            val base = (hour - 1) * 2
            halfHourOff[base] = firstOff
            halfHourOff[base + 1] = secondOff
        }

        val intervals = mutableListOf<TimeInterval>()
        var slot = 0
        while (slot < 48) {
            if (!halfHourOff[slot]) {
                slot++
                continue
            }
            val start = slot
            while (slot < 48 && halfHourOff[slot]) slot++
            intervals.add(TimeInterval(start * 30, slot * 30))
        }
        return intervals
    }

    private fun resolvePublishedAt(root: JsonObject, factObj: JsonObject): String {
        val factUpdate = runCatching { factObj["update"]?.jsonPrimitive?.content }.getOrNull()
        if (!factUpdate.isNullOrBlank()) {
            runCatching {
                LocalDateTime.parse(factUpdate.trim(), kyivUpdateFormatter)
                    .atZone(KyivTime.ZONE)
                    .toOffsetDateTime()
                    .toString()
            }.getOrNull()?.let { return it }
        }
        val lastUpdated = runCatching { root["lastUpdated"]?.jsonPrimitive?.content }.getOrNull()
        if (!lastUpdated.isNullOrBlank()) {
            runCatching { OffsetDateTime.parse(lastUpdated).toString() }.getOrNull()?.let { return it }
        }
        return Instant.now().toString()
    }
}

class YasnoPlannedOutagesParser {
    fun parseSchedulesByDate(jsonStr: String): Map<LocalDate, DailySchedule> {
        if (jsonStr.isBlank()) return emptyMap()
        val root = runCatching { sharedJson.parseToJsonElement(jsonStr).jsonObject }.getOrNull()
            ?: return emptyMap()

        val queuesByDate = linkedMapOf<LocalDate, MutableMap<String, List<TimeInterval>>>()
        val updatedByDate = linkedMapOf<LocalDate, OffsetDateTime>()
        val emergencyByDate = linkedMapOf<LocalDate, Boolean>()

        for ((queueKey, queueEl) in root) {
            val normQueue = SubQueueHelper.normalize(queueKey)
            if (!SubQueueHelper.isValid(normQueue)) continue
            val queueObj = queueEl as? JsonObject ?: continue

            val updatedOn = runCatching {
                queueObj["updatedOn"]?.jsonPrimitive?.content?.let { OffsetDateTime.parse(it) }
            }.getOrNull() ?: OffsetDateTime.now(KyivTime.ZONE)

            processDay(queueObj, "today", normQueue, updatedOn, queuesByDate, updatedByDate, emergencyByDate)
            processDay(queueObj, "tomorrow", normQueue, updatedOn, queuesByDate, updatedByDate, emergencyByDate)
        }

        return queuesByDate.mapValues { (date, queues) ->
            DailySchedule(
                targetDateIso = date.toString(),
                publishedAtIso = (updatedByDate[date] ?: OffsetDateTime.now(KyivTime.ZONE)).toString(),
                queues = queues,
                isEmergencyShutdown = emergencyByDate[date] == true
            )
        }
    }

    private fun processDay(
        queueObj: JsonObject,
        propName: String,
        normQueue: String,
        updatedOn: OffsetDateTime,
        queuesByDate: MutableMap<LocalDate, MutableMap<String, List<TimeInterval>>>,
        updatedByDate: MutableMap<LocalDate, OffsetDateTime>,
        emergencyByDate: MutableMap<LocalDate, Boolean>
    ) {
        val dayObj = queueObj[propName] as? JsonObject ?: return
        val status = runCatching { dayObj["status"]?.jsonPrimitive?.content }.getOrNull()?.trim().orEmpty()
        if (status.equals("WaitingForSchedule", ignoreCase = true)) return

        val dateStr = runCatching { dayObj["date"]?.jsonPrimitive?.content }.getOrNull() ?: return
        val targetDate = runCatching {
            OffsetDateTime.parse(dateStr).atZoneSameInstant(KyivTime.ZONE).toLocalDate()
        }.getOrNull() ?: return

        val isEmergency = status.equals("EmergencyShutdowns", ignoreCase = true)
        val intervals = mutableListOf<TimeInterval>()

        val slots = runCatching { dayObj["slots"]?.jsonArray }.getOrNull()
        if (slots != null) {
            for (slotEl in slots) {
                val slotObj = slotEl as? JsonObject ?: continue
                val type = runCatching { slotObj["type"]?.jsonPrimitive?.content }.getOrNull()?.trim().orEmpty()
                if (type.isEmpty() || type.equals("NotPlanned", ignoreCase = true)) continue
                val startMin = runCatching { slotObj["start"]?.jsonPrimitive?.intOrNull }.getOrNull() ?: continue
                val endMin = runCatching { slotObj["end"]?.jsonPrimitive?.intOrNull }.getOrNull() ?: continue
                if (startMin in 0 until 1440 && endMin in (startMin + 1)..1440) {
                    intervals.add(TimeInterval(startMin, endMin))
                }
            }
        }

        val dayQueues = queuesByDate.getOrPut(targetDate) { linkedMapOf() }
        dayQueues[normQueue] = TimeInterval.mergeAdjacentOrOverlapping(intervals)

        val prevUpdated = updatedByDate[targetDate]
        if (prevUpdated == null || updatedOn.isAfter(prevUpdated)) {
            updatedByDate[targetDate] = updatedOn
        }
        if (isEmergency) emergencyByDate[targetDate] = true
    }
}

class CherkasyTelegramParser {
    private val monthMap = mapOf(
        "січня" to 1, "січень" to 1, "січні" to 1,
        "лютого" to 2, "лютий" to 2, "лютому" to 2,
        "березня" to 3, "березень" to 3, "березні" to 3,
        "квітня" to 4, "квітень" to 4, "квітні" to 4,
        "травня" to 5, "травень" to 5, "травні" to 5,
        "червня" to 6, "червень" to 6, "червні" to 6,
        "липня" to 7, "липень" to 7, "липні" to 7,
        "серпня" to 8, "серпень" to 8, "серпні" to 8,
        "вересня" to 9, "вересень" to 9, "вересні" to 9,
        "жовтня" to 10, "жовтень" to 10, "жовтні" to 10,
        "листопада" to 11, "листопад" to 11, "листопаді" to 11,
        "грудня" to 12, "грудень" to 12, "грудні" to 12
    )

    private val monthsPattern = monthMap.keys.joinToString("|")
    private val gpvMarkerRegex = Regex("(?i)(?:^|[^\\p{L}])ГПВ(?:$|[^\\p{L}])|Години\\s+відсутності\\s+електропостачання")
    private val hoursHeaderRegex = Regex("(?i)Години\\s+відсутності\\s+електропостачання")
    private val cancellationRegex = Regex("(?i)(?:ГПВ|відключен\\p{L}*|графік\\p{L}*)[^\\n]{0,80}(?:скасован|відмінен|не\\s+застосов|без\\s+відключен)|(?:скасован\\p{L}*|відмінен\\p{L}*)[^\\n]{0,80}(?:ГПВ|відключен)")
    private val contextualNaDateRegex = Regex("(?i)\\bна\\s+(?<day>[0-3]?\\d)\\s+(?<month>$monthsPattern)(?:\\s+(?<year>20\\d{2}))?\\b")
    private val contextualRangeDateRegex = Regex("(?i)\\b(?<day>[0-3]?\\d)\\s+(?<month>$monthsPattern)(?:\\s+(?<year>20\\d{2}))?\\s+з\\s+\\d{1,2}:\\d{2}\\s+до\\s+\\d{1,2}:\\d{2}")
    private val generalDateRegex = Regex("(?i)\\b(?<day>[0-3]?\\d)\\s+(?<month>$monthsPattern)(?:\\s+(?<year>20\\d{2}))?\\b")
    private val numericDateRegex = Regex("\\b(?<day>[0-3]?\\d)\\.(?<monthNum>0?\\d|1[0-2])\\.(?<year>20\\d{2})\\b")
    private val queueEntryRegex = Regex("(?<!\\d)(?<queue>[1-6]\\.[12])(?!\\d)\\s*(?:підчерга|черга)?\\s*[:\\-–—]?\\s*(?<intervals>\\d{1,2}:\\d{2}\\s*[-–—−]\\s*\\d{1,2}:\\d{2}(?:\\s*[,;]\\s*\\d{1,2}:\\d{2}\\s*[-–—−]\\s*\\d{1,2}:\\d{2}|\\s+\\d{1,2}:\\d{2}\\s*[-–—−]\\s*\\d{1,2}:\\d{2})*)")
    private val timeIntervalRegex = Regex("(?<start>\\d{1,2}:\\d{2})\\s*[-–—−]\\s*(?<end>\\d{1,2}:\\d{2})")

    fun parseLatestSchedulesByDate(html: String): Map<LocalDate, DailySchedule> {
        if (html.isBlank()) return emptyMap()
        val doc = Jsoup.parse(html)
        val messages = doc.select("div.tgme_widget_message")
        val parsed = mutableListOf<DailySchedule>()

        for (msg in messages) {
            val textEl = msg.selectFirst("div.tgme_widget_message_text") ?: continue
            val dtStr = msg.selectFirst("time[datetime]")?.attr("datetime") ?: continue
            val publishedAt = runCatching { OffsetDateTime.parse(dtStr) }.getOrNull() ?: continue
            val postId = msg.attr("data-post").substringAfterLast("/").toIntOrNull()
            val plainText = extractPlainTextWithNewlines(textEl)

            parsePostText(plainText, publishedAt, postId)?.let { parsed.add(it) }
        }

        return parsed
            .groupBy { it.targetDate() }
            .mapValues { (_, list) ->
                list.sortedWith(
                    compareByDescending<DailySchedule> { OffsetDateTime.parse(it.publishedAtIso) }
                        .thenByDescending { it.postId ?: Int.MIN_VALUE }
                ).first()
            }
    }

    private fun parsePostText(plainText: String, publishedAt: OffsetDateTime, postId: Int?): DailySchedule? {
        if (plainText.isBlank() || !gpvMarkerRegex.containsMatchIn(plainText)) return null
        val queues = parseQueues(plainText)
        if (queues.isEmpty() && !hoursHeaderRegex.containsMatchIn(plainText) && !cancellationRegex.containsMatchIn(plainText)) {
            return null
        }
        val targetDate = extractTargetDate(plainText, publishedAt) ?: return null
        return DailySchedule(
            targetDateIso = targetDate.toString(),
            publishedAtIso = publishedAt.toString(),
            queues = queues,
            postId = postId
        )
    }

    private fun parseQueues(text: String): Map<String, List<TimeInterval>> {
        val temp = linkedMapOf<String, MutableList<TimeInterval>>()
        for (m in queueEntryRegex.findAll(text)) {
            val q = m.groups["queue"]?.value ?: continue
            if (!SubQueueHelper.isValidStandard(q)) continue
            val blob = m.groups["intervals"]?.value ?: continue
            val list = mutableListOf<TimeInterval>()
            for (im in timeIntervalRegex.findAll(blob)) {
                val start = im.groups["start"]?.value ?: continue
                val end = im.groups["end"]?.value ?: continue
                TimeInterval.tryParse(start, end)?.let { list.add(it) }
            }
            if (list.isNotEmpty()) {
                temp.getOrPut(q) { mutableListOf() }.addAll(list)
            }
        }
        return temp.mapValues { (_, list) -> list.sorted().distinct() }
    }

    private fun extractTargetDate(text: String, publishedAt: OffsetDateTime): LocalDate? {
        val firstQueue = queueEntryRegex.find(text)
        val header = if (firstQueue != null) text.substring(0, firstQueue.range.first) else text

        val match = contextualNaDateRegex.find(header)
            ?: contextualRangeDateRegex.find(header)
            ?: contextualNaDateRegex.find(text)
            ?: contextualRangeDateRegex.find(text)
            ?: generalDateRegex.find(header)
            ?: generalDateRegex.find(text)

        if (match != null) {
            val day = match.groups["day"]?.value?.toIntOrNull() ?: return null
            val monthName = match.groups["month"]?.value?.lowercase() ?: return null
            val month = monthMap[monthName] ?: return null
            val explicitYear = match.groups["year"]?.value?.toIntOrNull()
            val year = resolveYear(day, month, explicitYear, publishedAt)
            return runCatching { LocalDate.of(year, month, day) }.getOrNull()
        }

        val numMatch = numericDateRegex.find(header) ?: numericDateRegex.find(text)
        if (numMatch != null) {
            val day = numMatch.groups["day"]?.value?.toIntOrNull() ?: return null
            val month = numMatch.groups["monthNum"]?.value?.toIntOrNull() ?: return null
            val year = numMatch.groups["year"]?.value?.toIntOrNull() ?: return null
            return runCatching { LocalDate.of(year, month, day) }.getOrNull()
        }

        return null
    }

    private fun resolveYear(day: Int, month: Int, explicitYear: Int?, publishedAt: OffsetDateTime): Int {
        if (explicitYear != null) return explicitYear
        val kyivDate = publishedAt.atZoneSameInstant(KyivTime.ZONE).toLocalDate()
        val year = kyivDate.year
        val candidate = runCatching { LocalDate.of(year, month, day) }.getOrNull()
        if (candidate == null) {
            if (month == 2 && day == 29) {
                if (Year.isLeap((year + 1).toLong())) return year + 1
                if (Year.isLeap((year - 1).toLong())) return year - 1
            }
            return year
        }
        val diffDays = java.time.temporal.ChronoUnit.DAYS.between(kyivDate, candidate)
        return when {
            diffDays < -180 -> year + 1
            diffDays > 180 -> year - 1
            else -> year
        }
    }

    private fun extractPlainTextWithNewlines(root: Element): String {
        val sb = StringBuilder()
        appendNode(root, sb)
        return sb.toString().replace('\u00A0', ' ').replace("\r\n", "\n").trim()
    }

    private fun appendNode(node: Node, sb: StringBuilder) {
        when (node) {
            is TextNode -> sb.append(node.text())
            is Element -> {
                if (node.tagName().equals("br", ignoreCase = true)) {
                    sb.append('\n')
                    return
                }
                val isBlock = node.tagName().equals("p", ignoreCase = true) ||
                    node.tagName().equals("div", ignoreCase = true)
                if (isBlock && sb.isNotEmpty() && sb.last() != '\n') sb.append('\n')
                for (child in node.childNodes()) appendNode(child, sb)
                if (isBlock && sb.isNotEmpty() && sb.last() != '\n') sb.append('\n')
            }
        }
    }
}
