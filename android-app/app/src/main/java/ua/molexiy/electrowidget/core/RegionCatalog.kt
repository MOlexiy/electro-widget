package ua.molexiy.electrowidget.core

enum class RegionSourceKind {
    FACT_JSON,
    YASNO_WITH_FACT_FALLBACK,
    TELEGRAM_WITH_FACT_FALLBACK
}

data class YasnoAddressConfig(
    val regionId: Int,
    val dsoId: Int,
    val hasCities: Boolean
)

data class RegionDefinition(
    val providerId: String,
    val regionName: String,
    val operatorName: String,
    val displayName: String,
    val shortBadgePrefix: String,
    val menuRegionLabel: String,
    val queueUnitSingular: String,
    val queueUnitShort: String,
    val defaultSubQueue: String,
    val availableQueues: List<String>,
    val sourceKind: RegionSourceKind,
    val primaryUrl: String,
    val fallbackUrl: String? = null,
    val yasnoAddress: YasnoAddressConfig? = null
) {
    val pickerTitle: String get() = "$regionName — $operatorName"
    val id: String get() = providerId
    val defaultQueue: String get() = defaultSubQueue
}

object RegionCatalog {
    const val DEFAULT_PROVIDER_ID = "kyiv"
    const val KYIV_CITY = "kyiv-city"
    const val KYIV_REGION = "kyiv"
    const val CHERKASY = "cherkasy"
    const val DNIPRO_DNEM = "dnipro-dnem"
    const val DNIPRO_CEK = "dnipro-cek"

    val all: List<RegionDefinition> = listOf(
        RegionDefinition(
            providerId = "kyiv-city",
            regionName = "м. Київ",
            operatorName = "ДТЕК КЕМ",
            displayName = "ДТЕК КЕМ (м. Київ)",
            shortBadgePrefix = "Київ",
            menuRegionLabel = "м. Київ",
            queueUnitSingular = "Група",
            queueUnitShort = "гр.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.KYIV_CITY_60,
            sourceKind = RegionSourceKind.YASNO_WITH_FACT_FALLBACK,
            primaryUrl = "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/25/dsos/902/planned-outages",
            fallbackUrl = "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/kyiv.json",
            yasnoAddress = YasnoAddressConfig(25, 902, hasCities = false)
        ),
        RegionDefinition(
            providerId = "kyiv",
            regionName = "Київська область",
            operatorName = "ДТЕК КРЕМ",
            displayName = "ДТЕК КРЕМ (Київська обл.)",
            shortBadgePrefix = "Крем",
            menuRegionLabel = "Київська обл.",
            queueUnitSingular = "Група",
            queueUnitShort = "гр.",
            defaultSubQueue = "5.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/kyiv-region.json",
            fallbackUrl = "https://raw.githubusercontent.com/Baskerville42/outage-data-ua/main/data/kyiv-region.json"
        ),
        RegionDefinition(
            providerId = "cherkasy",
            regionName = "Черкаська область",
            operatorName = "АТ «Черкасиобленерго»",
            displayName = "АТ «Черкасиобленерго» (Черкаська обл.)",
            shortBadgePrefix = "Черкаси",
            menuRegionLabel = "Черкаси",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.TELEGRAM_WITH_FACT_FALLBACK,
            primaryUrl = "https://t.me/s/pat_cherkasyoblenergo",
            fallbackUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Cherkasyoblenergo.json"
        ),
        RegionDefinition(
            providerId = "dnipro-dnem",
            regionName = "Дніпропетровська область",
            operatorName = "ДТЕК ДнЕМ",
            displayName = "ДТЕК ДнЕМ (Дніпро та обл.)",
            shortBadgePrefix = "Дніпро",
            menuRegionLabel = "Дніпро (ДнЕМ)",
            queueUnitSingular = "Група",
            queueUnitShort = "гр.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.DNIPRO_DNEM_18,
            sourceKind = RegionSourceKind.YASNO_WITH_FACT_FALLBACK,
            primaryUrl = "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/3/dsos/301/planned-outages",
            fallbackUrl = "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/dnipro.json",
            yasnoAddress = YasnoAddressConfig(3, 301, hasCities = true)
        ),
        RegionDefinition(
            providerId = "dnipro-cek",
            regionName = "Дніпропетровська область",
            operatorName = "ПрАТ «ЦЕК»",
            displayName = "ПрАТ «ЦЕК» (Дніпро та обл.)",
            shortBadgePrefix = "ЦЕК",
            menuRegionLabel = "Дніпро (ЦЕК)",
            queueUnitSingular = "Група",
            queueUnitShort = "гр.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.YASNO_WITH_FACT_FALLBACK,
            primaryUrl = "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/3/dsos/303/planned-outages",
            fallbackUrl = null,
            yasnoAddress = YasnoAddressConfig(3, 303, hasCities = true)
        ),
        RegionDefinition(
            providerId = "vinnytsia",
            regionName = "Вінницька область",
            operatorName = "АТ «Вінницяобленерго»",
            displayName = "АТ «Вінницяобленерго» (Вінницька обл.)",
            shortBadgePrefix = "Вінниця",
            menuRegionLabel = "Вінницька обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Vinnytsiaoblenerho.json",
            fallbackUrl = "https://raw.githubusercontent.com/vn-progr/gpv-voe-vinnytsia/main/data/Vinnytsiaoblenerho.json"
        ),
        RegionDefinition(
            providerId = "volyn",
            regionName = "Волинська область",
            operatorName = "ПрАТ «Волиньобленерго»",
            displayName = "ПрАТ «Волиньобленерго» (Волинська обл.)",
            shortBadgePrefix = "Волинь",
            menuRegionLabel = "Волинська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Volynoblenerho.json"
        ),
        RegionDefinition(
            providerId = "zhytomyr",
            regionName = "Житомирська область",
            operatorName = "АТ «Житомиробленерго»",
            displayName = "АТ «Житомиробленерго» (Житомирська обл.)",
            shortBadgePrefix = "Житомир",
            menuRegionLabel = "Житомирська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Zhytomyroblenergo.json"
        ),
        RegionDefinition(
            providerId = "zakarpattia",
            regionName = "Закарпатська область",
            operatorName = "ПрАТ «Закарпаттяобленерго»",
            displayName = "ПрАТ «Закарпаттяобленерго» (Закарпатська обл.)",
            shortBadgePrefix = "Закарпаття",
            menuRegionLabel = "Закарпатська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Zakarpattiaoblenerho.json"
        ),
        RegionDefinition(
            providerId = "zaporizhzhia",
            regionName = "Запорізька область",
            operatorName = "ПАТ «Запоріжжяобленерго»",
            displayName = "ПАТ «Запоріжжяобленерго» (Запорізька обл.)",
            shortBadgePrefix = "Запоріжжя",
            menuRegionLabel = "Запорізька обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Zaporizhzhiaoblenergo.json"
        ),
        RegionDefinition(
            providerId = "ivano-frankivsk",
            regionName = "Івано-Франківська область",
            operatorName = "АТ «Прикарпаттяобленерго»",
            displayName = "АТ «Прикарпаттяобленерго» (Івано-Франківська обл.)",
            shortBadgePrefix = "Франківськ",
            menuRegionLabel = "Івано-Франківська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Prykarpattiaoblenerho.json"
        ),
        RegionDefinition(
            providerId = "kirovohrad",
            regionName = "Кіровоградська область",
            operatorName = "ПрАТ «Кіровоградобленерго»",
            displayName = "ПрАТ «Кіровоградобленерго» (Кіровоградська обл.)",
            shortBadgePrefix = "Кропивн.",
            menuRegionLabel = "Кіровоградська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Kirovohradoblenerho.json"
        ),
        RegionDefinition(
            providerId = "lviv",
            regionName = "Львівська область",
            operatorName = "ПрАТ «Львівобленерго»",
            displayName = "ПрАТ «Львівобленерго» (Львівська обл.)",
            shortBadgePrefix = "Львів",
            menuRegionLabel = "Львівська обл.",
            queueUnitSingular = "Група",
            queueUnitShort = "гр.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Lvivoblenerho.json"
        ),
        RegionDefinition(
            providerId = "mykolaiv",
            regionName = "Миколаївська область",
            operatorName = "АТ «Миколаївобленерго»",
            displayName = "АТ «Миколаївобленерго» (Миколаївська обл.)",
            shortBadgePrefix = "Миколаїв",
            menuRegionLabel = "Миколаївська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Mykolaivoblenerho.json"
        ),
        RegionDefinition(
            providerId = "odesa",
            regionName = "Одеська область",
            operatorName = "ДТЕК ОЕМ",
            displayName = "ДТЕК ОЕМ (Одеська обл.)",
            shortBadgePrefix = "Одеса",
            menuRegionLabel = "Одеська обл.",
            queueUnitSingular = "Група",
            queueUnitShort = "гр.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/odesa.json",
            fallbackUrl = "https://raw.githubusercontent.com/Baskerville42/outage-data-ua/main/data/odesa.json"
        ),
        RegionDefinition(
            providerId = "poltava",
            regionName = "Полтавська область",
            operatorName = "АТ «Полтаваобленерго»",
            displayName = "АТ «Полтаваобленерго» (Полтавська обл.)",
            shortBadgePrefix = "Полтава",
            menuRegionLabel = "Полтавська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Poltavaoblenergo.json",
            fallbackUrl = "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/poltava.json"
        ),
        RegionDefinition(
            providerId = "rivne",
            regionName = "Рівненська область",
            operatorName = "ПрАТ «Рівнеобленерго»",
            displayName = "ПрАТ «Рівнеобленерго» (Рівненська обл.)",
            shortBadgePrefix = "Рівне",
            menuRegionLabel = "Рівненська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Rivneoblenergo.json"
        ),
        RegionDefinition(
            providerId = "sumy",
            regionName = "Сумська область",
            operatorName = "АТ «Сумиобленерго»",
            displayName = "АТ «Сумиобленерго» (Сумська обл.)",
            shortBadgePrefix = "Суми",
            menuRegionLabel = "Сумська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Sumyoblenerho.json"
        ),
        RegionDefinition(
            providerId = "ternopil",
            regionName = "Тернопільська область",
            operatorName = "ВАТ «Тернопільобленерго»",
            displayName = "ВАТ «Тернопільобленерго» (Тернопільська обл.)",
            shortBadgePrefix = "Тернопіль",
            menuRegionLabel = "Тернопільська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Ternopiloblenerho.json"
        ),
        RegionDefinition(
            providerId = "kharkiv",
            regionName = "Харківська область",
            operatorName = "АТ «Харківобленерго»",
            displayName = "АТ «Харківобленерго» (Харківська обл.)",
            shortBadgePrefix = "Харків",
            menuRegionLabel = "Харківська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Kharkivoblenerho.json"
        ),
        RegionDefinition(
            providerId = "khmelnytskyi",
            regionName = "Хмельницька область",
            operatorName = "АТ «Хмельницькобленерго»",
            displayName = "АТ «Хмельницькобленерго» (Хмельницька обл.)",
            shortBadgePrefix = "Хмельн.",
            menuRegionLabel = "Хмельницька обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Khmelnytskoblenerho.json"
        ),
        RegionDefinition(
            providerId = "chernivtsi",
            regionName = "Чернівецька область",
            operatorName = "АТ «Чернівціобленерго»",
            displayName = "АТ «Чернівціобленерго» (Чернівецька обл.)",
            shortBadgePrefix = "Чернівці",
            menuRegionLabel = "Чернівецька обл.",
            queueUnitSingular = "Група",
            queueUnitShort = "гр.",
            defaultSubQueue = "1",
            availableQueues = SubQueueHelper.INTEGER_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Chernivtsioblenerho.json"
        ),
        RegionDefinition(
            providerId = "chernihiv",
            regionName = "Чернігівська область",
            operatorName = "АТ «Чернігівобленерго»",
            displayName = "АТ «Чернігівобленерго» (Чернігівська обл.)",
            shortBadgePrefix = "Чернігів",
            menuRegionLabel = "Чернігівська обл.",
            queueUnitSingular = "Черга",
            queueUnitShort = "ч.",
            defaultSubQueue = "1.1",
            availableQueues = SubQueueHelper.STANDARD_12,
            sourceKind = RegionSourceKind.FACT_JSON,
            primaryUrl = "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Chernihivoblenergo.json"
        )
    )

    private val byId: Map<String, RegionDefinition> = all.associateBy { it.providerId.lowercase() }

    fun normalizeProviderId(providerId: String?): String =
        byId[providerId?.trim()?.lowercase()]?.providerId ?: DEFAULT_PROVIDER_ID

    fun normalizeId(providerId: String?): String = normalizeProviderId(providerId)

    fun getById(providerId: String?): RegionDefinition =
        byId[providerId?.trim()?.lowercase()] ?: byId.getValue(DEFAULT_PROVIDER_ID)

    fun isValidQueueForRegion(providerId: String?, subQueue: String?): Boolean {
        if (subQueue.isNullOrBlank()) return false
        val region = getById(providerId)
        val norm = SubQueueHelper.normalize(subQueue)
        if (norm in region.availableQueues) return true
        return region.yasnoAddress != null && SubQueueHelper.isValid(norm)
    }
}
