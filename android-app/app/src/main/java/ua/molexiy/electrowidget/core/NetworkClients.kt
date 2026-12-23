package ua.molexiy.electrowidget.core

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import okhttp3.CacheControl
import okhttp3.ConnectionPool
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.ResponseBody
import java.io.IOException
import java.net.URLEncoder
import java.nio.charset.StandardCharsets
import java.time.LocalDate
import java.util.concurrent.TimeUnit

object HttpFactory {
    const val MAX_RESPONSE_BYTES = 4L * 1024L * 1024L // 4 MB safety cap

    val client: OkHttpClient by lazy {
        OkHttpClient.Builder()
            .connectionPool(ConnectionPool(4, 2, TimeUnit.MINUTES))
            .connectTimeout(12, TimeUnit.SECONDS)
            .readTimeout(15, TimeUnit.SECONDS)
            .callTimeout(20, TimeUnit.SECONDS)
            .build()
    }

    fun readBoundedUtf8(body: ResponseBody?): String {
        if (body == null) return ""
        val declaredLen = body.contentLength()
        if (declaredLen > MAX_RESPONSE_BYTES) {
            throw IOException("Response too large ($declaredLen bytes)")
        }
        val source = body.source()
        source.request(MAX_RESPONSE_BYTES + 1)
        if (source.buffer.size > MAX_RESPONSE_BYTES) {
            throw IOException("Response exceeded 4 MB limit")
        }
        return source.readString(StandardCharsets.UTF_8)
    }
}

class ScheduleFetcher(
    private val httpClient: OkHttpClient = HttpFactory.client,
    private val factParser: FactJsonScheduleParser = FactJsonScheduleParser(),
    private val yasnoParser: YasnoPlannedOutagesParser = YasnoPlannedOutagesParser(),
    private val telegramParser: CherkasyTelegramParser = CherkasyTelegramParser()
) {
    suspend fun fetchSchedules(region: RegionDefinition): Map<LocalDate, DailySchedule> =
        withContext(Dispatchers.IO) {
            var primaryError: Throwable? = null
            try {
                val payload = fetchText(region.primaryUrl)
                val parsed = when (region.sourceKind) {
                    RegionSourceKind.YASNO_WITH_FACT_FALLBACK -> yasnoParser.parseSchedulesByDate(payload)
                    RegionSourceKind.TELEGRAM_WITH_FACT_FALLBACK -> telegramParser.parseLatestSchedulesByDate(payload)
                    RegionSourceKind.FACT_JSON -> factParser.parseSchedulesByDate(payload)
                }
                if (parsed.isNotEmpty() || region.fallbackUrl.isNullOrBlank()) {
                    return@withContext parsed
                }
            } catch (ex: Throwable) {
                primaryError = ex
                if (region.fallbackUrl.isNullOrBlank()) throw ex
            }

            val fallback = region.fallbackUrl
            if (!fallback.isNullOrBlank()) {
                try {
                    val json = fetchText(fallback)
                    return@withContext factParser.parseSchedulesByDate(json)
                } catch (fallbackEx: Throwable) {
                    throw (primaryError ?: fallbackEx)
                }
            }

            emptyMap()
        }

    private fun fetchText(url: String): String {
        val request = Request.Builder()
            .url(url)
            .cacheControl(CacheControl.FORCE_NETWORK)
            .header("User-Agent", "Mozilla/5.0 (Linux; Android 14) ElectroWidget/3.1")
            .header("Accept-Language", "uk-UA,uk;q=0.9,en;q=0.8")
            .build()

        httpClient.newCall(request).execute().use { response ->
            if (!response.isSuccessful) {
                throw IOException("HTTP ${response.code} for $url")
            }
            return HttpFactory.readBoundedUtf8(response.body)
        }
    }
}

class YasnoAddressClient(
    private val httpClient: OkHttpClient = HttpFactory.client
) {
    private val json = Json { ignoreUnknownKeys = true }
    private val baseUrl = "https://app.yasno.ua/api/blackout-service/public/shutdowns"

    suspend fun searchCities(regionId: Int, dsoId: Int, query: String): List<AddressLookupItem> =
        withContext(Dispatchers.IO) {
            val q = query.trim()
            if (q.length < 2) return@withContext emptyList()
            val encoded = URLEncoder.encode(q, "UTF-8")
            val body = getJson("$baseUrl/addresses/v2/cities?regionId=$regionId&query=$encoded&dsoId=$dsoId")
            json.decodeFromString<List<AddressLookupItem>>(body)
        }

    suspend fun searchStreets(regionId: Int, dsoId: Int, cityId: Int?, query: String): List<AddressLookupItem> =
        withContext(Dispatchers.IO) {
            val q = query.trim()
            if (q.length < 2) return@withContext emptyList()
            val encoded = URLEncoder.encode(q, "UTF-8")
            val cityParam = if (cityId != null && cityId > 0) "&cityId=$cityId" else ""
            val body = getJson("$baseUrl/addresses/v2/streets?regionId=$regionId$cityParam&query=$encoded&dsoId=$dsoId")
            json.decodeFromString<List<AddressLookupItem>>(body)
        }

    suspend fun searchHouses(regionId: Int, dsoId: Int, cityId: Int?, streetId: Int, query: String = ""): List<AddressLookupItem> =
        withContext(Dispatchers.IO) {
            val encoded = URLEncoder.encode(query.trim(), "UTF-8")
            val cityParam = if (cityId != null && cityId > 0) "&cityId=$cityId" else ""
            val body = getJson("$baseUrl/addresses/v2/houses?regionId=$regionId$cityParam&streetId=$streetId&query=$encoded&dsoId=$dsoId")
            json.decodeFromString<List<AddressLookupItem>>(body)
        }

    suspend fun resolveGroup(regionId: Int, dsoId: Int, cityId: Int?, streetId: Int, houseId: Int): ResolvedAddressGroup? =
        withContext(Dispatchers.IO) {
            val cityParam = if (cityId != null && cityId > 0) "&cityId=$cityId" else ""
            val body = getJson("$baseUrl/addresses/v2/group?regionId=$regionId$cityParam&streetId=$streetId&houseId=$houseId&dsoId=$dsoId")
            val resolved = json.decodeFromString<ResolvedAddressGroup>(body)
            if (resolved.group > 0 && resolved.subgroup > 0) resolved else null
        }

    private fun getJson(url: String): String {
        val request = Request.Builder()
            .url(url)
            .header("User-Agent", "Mozilla/5.0 (Linux; Android 14) ElectroWidget/3.1")
            .header("Accept", "application/json")
            .build()

        httpClient.newCall(request).execute().use { response ->
            if (!response.isSuccessful) throw IOException("HTTP ${response.code}")
            return HttpFactory.readBoundedUtf8(response.body)
        }
    }
}
