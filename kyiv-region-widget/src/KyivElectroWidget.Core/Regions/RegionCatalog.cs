using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Providers;

namespace KyivElectroWidget.Core.Regions;

public enum RegionSourceKind
{
    FactJson,
    YasnoWithFactFallback,
    TelegramWithFactFallback
}

public sealed record YasnoAddressConfig(int RegionId, int DsoId, bool HasCities);

public sealed record RegionDefinition(
    string ProviderId,
    string RegionName,
    string OperatorName,
    string DisplayName,
    string ShortBadgePrefix,
    string MenuRegionLabel,
    string QueueUnitSingular,
    string QueueUnitShort,
    string DefaultSubQueue,
    IReadOnlyList<string> AvailableQueues,
    RegionSourceKind SourceKind,
    string PrimaryUrl,
    string? FallbackUrl = null,
    string SourceDescription = "",
    YasnoAddressConfig? YasnoAddress = null)
{
    public string PickerTitle => $"{RegionName} — {OperatorName}";
}

public static class RegionCatalog
{
    public const string DefaultProviderId = "kyiv";

    public static readonly IReadOnlyList<RegionDefinition> All =
    [
        new(
            ProviderId: "kyiv-city",
            RegionName: "м. Київ",
            OperatorName: "ДТЕК КЕМ",
            DisplayName: "ДТЕК КЕМ (м. Київ)",
            ShortBadgePrefix: "Київ",
            MenuRegionLabel: "м. Київ",
            QueueUnitSingular: "Група",
            QueueUnitShort: "гр.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.KyivCity60,
            SourceKind: RegionSourceKind.YasnoWithFactFallback,
            PrimaryUrl: "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/25/dsos/902/planned-outages",
            FallbackUrl: "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/kyiv.json",
            SourceDescription: "app.yasno.ua (ДТЕК КЕМ)",
            YasnoAddress: new YasnoAddressConfig(25, 902, HasCities: false)),

        new(
            ProviderId: "kyiv",
            RegionName: "Київська область",
            OperatorName: "ДТЕК КРЕМ",
            DisplayName: "ДТЕК КРЕМ (Київська обл.)",
            ShortBadgePrefix: "Крем",
            MenuRegionLabel: "Київська обл.",
            QueueUnitSingular: "Група",
            QueueUnitShort: "гр.",
            DefaultSubQueue: "5.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/kyiv-region.json",
            FallbackUrl: "https://raw.githubusercontent.com/Baskerville42/outage-data-ua/main/data/kyiv-region.json",
            SourceDescription: "outage-data-ua/kyiv-region.json"),

        new(
            ProviderId: "cherkasy",
            RegionName: "Черкаська область",
            OperatorName: "АТ «Черкасиобленерго»",
            DisplayName: "АТ «Черкасиобленерго» (Черкаська обл.)",
            ShortBadgePrefix: "Черкаси",
            MenuRegionLabel: "Черкаси",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.TelegramWithFactFallback,
            PrimaryUrl: "https://t.me/s/pat_cherkasyoblenergo",
            FallbackUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Cherkasyoblenergo.json",
            SourceDescription: "t.me/pat_cherkasyoblenergo"),

        new(
            ProviderId: "dnipro-dnem",
            RegionName: "Дніпропетровська область",
            OperatorName: "ДТЕК ДнЕМ",
            DisplayName: "ДТЕК ДнЕМ (Дніпро та обл.)",
            ShortBadgePrefix: "Дніпро",
            MenuRegionLabel: "Дніпро (ДнЕМ)",
            QueueUnitSingular: "Група",
            QueueUnitShort: "гр.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.DniproDnem18,
            SourceKind: RegionSourceKind.YasnoWithFactFallback,
            PrimaryUrl: "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/3/dsos/301/planned-outages",
            FallbackUrl: "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/dnipro.json",
            SourceDescription: "app.yasno.ua (ДТЕК ДнЕМ)",
            YasnoAddress: new YasnoAddressConfig(3, 301, HasCities: true)),

        new(
            ProviderId: "dnipro-cek",
            RegionName: "Дніпропетровська область",
            OperatorName: "ПрАТ «ЦЕК»",
            DisplayName: "ПрАТ «ЦЕК» (Дніпро та обл.)",
            ShortBadgePrefix: "ЦЕК",
            MenuRegionLabel: "Дніпро (ЦЕК)",
            QueueUnitSingular: "Група",
            QueueUnitShort: "гр.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.YasnoWithFactFallback,
            PrimaryUrl: "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/3/dsos/303/planned-outages",
            FallbackUrl: null,
            SourceDescription: "app.yasno.ua (ЦЕК)",
            YasnoAddress: new YasnoAddressConfig(3, 303, HasCities: true)),

        new(
            ProviderId: "vinnytsia",
            RegionName: "Вінницька область",
            OperatorName: "АТ «Вінницяобленерго»",
            DisplayName: "АТ «Вінницяобленерго» (Вінницька обл.)",
            ShortBadgePrefix: "Вінниця",
            MenuRegionLabel: "Вінницька обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Vinnytsiaoblenerho.json",
            FallbackUrl: "https://raw.githubusercontent.com/vn-progr/gpv-voe-vinnytsia/main/data/Vinnytsiaoblenerho.json",
            SourceDescription: "eos_ua/Vinnytsiaoblenerho.json"),

        new(
            ProviderId: "volyn",
            RegionName: "Волинська область",
            OperatorName: "ПрАТ «Волиньобленерго»",
            DisplayName: "ПрАТ «Волиньобленерго» (Волинська обл.)",
            ShortBadgePrefix: "Волинь",
            MenuRegionLabel: "Волинська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Volynoblenerho.json",
            SourceDescription: "eos_ua/Volynoblenerho.json"),

        new(
            ProviderId: "zhytomyr",
            RegionName: "Житомирська область",
            OperatorName: "АТ «Житомиробленерго»",
            DisplayName: "АТ «Житомиробленерго» (Житомирська обл.)",
            ShortBadgePrefix: "Житомир",
            MenuRegionLabel: "Житомирська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Zhytomyroblenergo.json",
            SourceDescription: "OE_OUTAGE_DATA/Zhytomyroblenergo.json"),

        new(
            ProviderId: "zakarpattia",
            RegionName: "Закарпатська область",
            OperatorName: "ПрАТ «Закарпаттяобленерго»",
            DisplayName: "ПрАТ «Закарпаттяобленерго» (Закарпатська обл.)",
            ShortBadgePrefix: "Закарпаття",
            MenuRegionLabel: "Закарпатська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Zakarpattiaoblenerho.json",
            SourceDescription: "OE_OUTAGE_DATA/Zakarpattiaoblenerho.json"),

        new(
            ProviderId: "zaporizhzhia",
            RegionName: "Запорізька область",
            OperatorName: "ПАТ «Запоріжжяобленерго»",
            DisplayName: "ПАТ «Запоріжжяобленерго» (Запорізька обл.)",
            ShortBadgePrefix: "Запоріжжя",
            MenuRegionLabel: "Запорізька обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Zaporizhzhiaoblenergo.json",
            SourceDescription: "OE_OUTAGE_DATA/Zaporizhzhiaoblenergo.json"),

        new(
            ProviderId: "ivano-frankivsk",
            RegionName: "Івано-Франківська область",
            OperatorName: "АТ «Прикарпаттяобленерго»",
            DisplayName: "АТ «Прикарпаттяобленерго» (Івано-Франківська обл.)",
            ShortBadgePrefix: "Франківськ",
            MenuRegionLabel: "Івано-Франківська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Prykarpattiaoblenerho.json",
            SourceDescription: "OE_OUTAGE_DATA/Prykarpattiaoblenerho.json"),

        new(
            ProviderId: "kirovohrad",
            RegionName: "Кіровоградська область",
            OperatorName: "ПрАТ «Кіровоградобленерго»",
            DisplayName: "ПрАТ «Кіровоградобленерго» (Кіровоградська обл.)",
            ShortBadgePrefix: "Кропивн.",
            MenuRegionLabel: "Кіровоградська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Kirovohradoblenerho.json",
            SourceDescription: "eos_ua/Kirovohradoblenerho.json"),

        new(
            ProviderId: "lviv",
            RegionName: "Львівська область",
            OperatorName: "ПрАТ «Львівобленерго»",
            DisplayName: "ПрАТ «Львівобленерго» (Львівська обл.)",
            ShortBadgePrefix: "Львів",
            MenuRegionLabel: "Львівська обл.",
            QueueUnitSingular: "Група",
            QueueUnitShort: "гр.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Lvivoblenerho.json",
            SourceDescription: "OE_OUTAGE_DATA/Lvivoblenerho.json"),

        new(
            ProviderId: "mykolaiv",
            RegionName: "Миколаївська область",
            OperatorName: "АТ «Миколаївобленерго»",
            DisplayName: "АТ «Миколаївобленерго» (Миколаївська обл.)",
            ShortBadgePrefix: "Миколаїв",
            MenuRegionLabel: "Миколаївська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Mykolaivoblenerho.json",
            SourceDescription: "eos_ua/Mykolaivoblenerho.json"),

        new(
            ProviderId: "odesa",
            RegionName: "Одеська область",
            OperatorName: "ДТЕК ОЕМ",
            DisplayName: "ДТЕК ОЕМ (Одеська обл.)",
            ShortBadgePrefix: "Одеса",
            MenuRegionLabel: "Одеська обл.",
            QueueUnitSingular: "Група",
            QueueUnitShort: "гр.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/odesa.json",
            FallbackUrl: "https://raw.githubusercontent.com/Baskerville42/outage-data-ua/main/data/odesa.json",
            SourceDescription: "outage-data-ua/odesa.json"),

        new(
            ProviderId: "poltava",
            RegionName: "Полтавська область",
            OperatorName: "АТ «Полтаваобленерго»",
            DisplayName: "АТ «Полтаваобленерго» (Полтавська обл.)",
            ShortBadgePrefix: "Полтава",
            MenuRegionLabel: "Полтавська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Poltavaoblenergo.json",
            FallbackUrl: "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/poltava.json",
            SourceDescription: "OE_OUTAGE_DATA/Poltavaoblenergo.json"),

        new(
            ProviderId: "rivne",
            RegionName: "Рівненська область",
            OperatorName: "ПрАТ «Рівнеобленерго»",
            DisplayName: "ПрАТ «Рівнеобленерго» (Рівненська обл.)",
            ShortBadgePrefix: "Рівне",
            MenuRegionLabel: "Рівненська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Rivneoblenergo.json",
            SourceDescription: "OE_OUTAGE_DATA/Rivneoblenergo.json"),

        new(
            ProviderId: "sumy",
            RegionName: "Сумська область",
            OperatorName: "АТ «Сумиобленерго»",
            DisplayName: "АТ «Сумиобленерго» (Сумська обл.)",
            ShortBadgePrefix: "Суми",
            MenuRegionLabel: "Сумська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Sumyoblenerho.json",
            SourceDescription: "eos_ua/Sumyoblenerho.json"),

        new(
            ProviderId: "ternopil",
            RegionName: "Тернопільська область",
            OperatorName: "ВАТ «Тернопільобленерго»",
            DisplayName: "ВАТ «Тернопільобленерго» (Тернопільська обл.)",
            ShortBadgePrefix: "Тернопіль",
            MenuRegionLabel: "Тернопільська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Ternopiloblenerho.json",
            SourceDescription: "OE_OUTAGE_DATA/Ternopiloblenerho.json"),

        new(
            ProviderId: "kharkiv",
            RegionName: "Харківська область",
            OperatorName: "АТ «Харківобленерго»",
            DisplayName: "АТ «Харківобленерго» (Харківська обл.)",
            ShortBadgePrefix: "Харків",
            MenuRegionLabel: "Харківська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Kharkivoblenerho.json",
            SourceDescription: "OE_OUTAGE_DATA/Kharkivoblenerho.json"),

        new(
            ProviderId: "khmelnytskyi",
            RegionName: "Хмельницька область",
            OperatorName: "АТ «Хмельницькобленерго»",
            DisplayName: "АТ «Хмельницькобленерго» (Хмельницька обл.)",
            ShortBadgePrefix: "Хмельн.",
            MenuRegionLabel: "Хмельницька обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Khmelnytskoblenerho.json",
            SourceDescription: "OE_OUTAGE_DATA/Khmelnytskoblenerho.json"),

        new(
            ProviderId: "chernivtsi",
            RegionName: "Чернівецька область",
            OperatorName: "АТ «Чернівціобленерго»",
            DisplayName: "АТ «Чернівціобленерго» (Чернівецька обл.)",
            ShortBadgePrefix: "Чернівці",
            MenuRegionLabel: "Чернівецька обл.",
            QueueUnitSingular: "Група",
            QueueUnitShort: "гр.",
            DefaultSubQueue: "1",
            AvailableQueues: SubQueueId.Integer12,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/oldevnet/eos_ua/main/data/Chernivtsioblenerho.json",
            SourceDescription: "eos_ua/Chernivtsioblenerho.json"),

        new(
            ProviderId: "chernihiv",
            RegionName: "Чернігівська область",
            OperatorName: "АТ «Чернігівобленерго»",
            DisplayName: "АТ «Чернігівобленерго» (Чернігівська обл.)",
            ShortBadgePrefix: "Чернігів",
            MenuRegionLabel: "Чернігівська обл.",
            QueueUnitSingular: "Черга",
            QueueUnitShort: "ч.",
            DefaultSubQueue: "1.1",
            AvailableQueues: SubQueueId.All,
            SourceKind: RegionSourceKind.FactJson,
            PrimaryUrl: "https://raw.githubusercontent.com/yaroslav2901/OE_OUTAGE_DATA/main/data/Chernihivoblenergo.json",
            SourceDescription: "OE_OUTAGE_DATA/Chernihivoblenergo.json")
    ];

    private static readonly Dictionary<string, RegionDefinition> ById =
        All.ToDictionary(r => r.ProviderId, StringComparer.OrdinalIgnoreCase);

    public static string NormalizeProviderId(string? providerId)
    {
        if (!string.IsNullOrWhiteSpace(providerId) && ById.TryGetValue(providerId.Trim(), out var region))
            return region.ProviderId;

        return DefaultProviderId;
    }

    public static RegionDefinition GetById(string? providerId)
    {
        if (!string.IsNullOrWhiteSpace(providerId) && ById.TryGetValue(providerId.Trim(), out var region))
            return region;

        return ById[DefaultProviderId];
    }

    public static bool IsValidQueueForRegion(string? providerId, string? subQueue)
    {
        if (string.IsNullOrWhiteSpace(subQueue))
            return false;

        var region = GetById(providerId);
        string normalized = SubQueueId.Normalize(subQueue);
        if (region.AvailableQueues.Contains(normalized, StringComparer.Ordinal))
            return true;

        return region.YasnoAddress is not null && SubQueueId.IsValid(normalized);
    }

    public static IScheduleProvider CreateProvider(string? providerId, HttpClient? httpClient = null) =>
        new CatalogScheduleProvider(GetById(providerId), httpClient);
}
