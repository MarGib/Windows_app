using System;
using System.Collections.Generic;
using System.Globalization;

namespace BatteryHealthMonitor.Services;

public enum AppLanguage
{
    Polish,
    English
}

public static class LocalizationService
{
    public static AppLanguage Current { get; private set; } = DetectOsLanguage();

    public static bool IsEnglish => Current == AppLanguage.English;

    public static event Action? LanguageChanged;

    public static AppLanguage DetectOsLanguage()
    {
        try
        {
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return string.Equals(iso, "pl", StringComparison.OrdinalIgnoreCase)
                ? AppLanguage.Polish
                : AppLanguage.English;
        }
        catch
        {
            return AppLanguage.English;
        }
    }

    public static void Toggle()
    {
        SetLanguage(Current == AppLanguage.Polish ? AppLanguage.English : AppLanguage.Polish);
    }

    public static void SetLanguage(AppLanguage lang)
    {
        if (Current == lang) return;
        Current = lang;
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        var dict = Current == AppLanguage.English ? En : Pl;
        return dict.TryGetValue(key, out string? value) ? value : key;
    }

    private static readonly Dictionary<string, string> Pl = new()
    {
        ["AppTitle"] = "Monitor Zdrowia Baterii",
        ["WindowTitle"] = "Monitor Zdrowia Baterii — Windows",
        ["LangButton"] = "EN",
        ["LangTooltip"] = "Przełącz język aplikacji (Polski / English)",
        ["DemoOn"] = "Wyłącz Demo",
        ["DemoOff"] = "Tryb Demo",
        ["ExportCsv"] = "Eksport CSV",
        ["ToTray"] = "Do zasobnika",
        ["Refresh"] = "↻ Odśwież",
        ["BannerReturnLive"] = "Wróć do danych na żywo",
        ["BannerEnableDemo"] = "Włącz tryb Demo",

        ["TabOverview"] = "Przegląd",
        ["TabRuntime"] = "Czas pracy i prognozy",
        ["TabHistory"] = "Historia i raport",
        ["TabDetails"] = "Szczegóły i zasilanie",
        ["TabTips"] = "Porady i diagnostyka",

        ["HealthTitle"] = "ZDROWIE BATERII",
        ["ChargeTitle"] = "POZIOM NAŁADOWANIA",
        ["WearTitle"] = "ZUŻYCIE BATERII",
        ["RuntimeTitle"] = "SZACOWANY CZAS PRACY",
        ["TimeToFullTitle"] = "CZAS DO PEŁNEGO NAŁADOWANIA",
        ["AcTitle"] = "ZASILANIE SIECIOWE (AC)",
        ["CapacityTitle"] = "POJEMNOŚĆ MAKS. / PROJEKTOWA",
        ["PowerVoltTempTitle"] = "MOC / NAPIĘCIE / TEMPERATURA",
        ["LookupTitle"] = "IDENTYFIKACJA I WYSZUKIWANIE ZAMIENNIKA BATERII",
        ["CopyField"] = "Kopiuj pole",
        ["CopyAll"] = "Kopiuj wszystko",
        ["SearchGoogle"] = "🔍 Szukaj w Google",
        ["OverallScore"] = "Ocena ogólna",
        ["LiveChartTitle"] = "Pobór / ładowanie mocy w czasie rzeczywistym (W)",
        ["FooterReady"] = "Gotowy • Odświeżanie co 3 s • Zamknięcie okna minimalizuje do zasobnika",
        ["LastUpdated"] = "Ostatnia aktualizacja",

        ["AcSource"] = "Zasilacz AC",
        ["DcSource"] = "Praca na baterii",
        ["DemoAc"] = "DEMO • Zasilacz AC",
        ["DemoDc"] = "DEMO • Bateria",
        ["NoBattery"] = "Brak baterii",
        ["HealthSub"] = "Zdrowie",
        ["BatterySub"] = "Bateria",
        ["WearPrefix"] = "Zużycie",
        ["CyclesPrefix"] = "Cykle ładowania",
        ["CyclesNA"] = "nieudostępnione",
        ["SamplesPrefix"] = "Próbki",
        ["PlanPrefix"] = "Plan",
        ["DevicePrefix"] = "Urządzenie",
        ["BatteryPrefix"] = "Bateria",
        ["OpenHtmlReport"] = "Generuj i otwórz raport HTML",
        ["CopyShort"] = "Kopiuj",

        ["TrayOpen"] = "Otwórz Monitor Zdrowia Baterii",
        ["TrayRefresh"] = "Odśwież statystyki",
        ["TrayCopyModel"] = "Kopiuj model baterii",
        ["TraySearch"] = "Szukaj zamiennika w Google",
        ["TrayExit"] = "Zakończ",
        ["TrayHintTitle"] = "Monitor Zdrowia Baterii",
        ["TrayHintText"] = "Aplikacja działa w zasobniku systemowym. Najedź myszką na ikonę, aby zobaczyć stan baterii."
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["AppTitle"] = "Battery Health Monitor",
        ["WindowTitle"] = "Battery Health Monitor — Windows",
        ["LangButton"] = "PL",
        ["LangTooltip"] = "Switch language (English / Polski)",
        ["DemoOn"] = "Exit Demo",
        ["DemoOff"] = "Demo Mode",
        ["ExportCsv"] = "Export CSV",
        ["ToTray"] = "To Tray",
        ["Refresh"] = "↻ Refresh",
        ["BannerReturnLive"] = "Back to live data",
        ["BannerEnableDemo"] = "Enable Demo Mode",

        ["TabOverview"] = "Overview",
        ["TabRuntime"] = "Runtime & Forecast",
        ["TabHistory"] = "History & Report",
        ["TabDetails"] = "Details & Power",
        ["TabTips"] = "Tips & Diagnostics",

        ["HealthTitle"] = "BATTERY HEALTH",
        ["ChargeTitle"] = "CHARGE LEVEL",
        ["WearTitle"] = "BATTERY WEAR",
        ["RuntimeTitle"] = "ESTIMATED RUNTIME",
        ["TimeToFullTitle"] = "TIME TO FULL CHARGE",
        ["AcTitle"] = "AC POWER CONNECTED",
        ["CapacityTitle"] = "MAX / DESIGN CAPACITY",
        ["PowerVoltTempTitle"] = "POWER / VOLTAGE / TEMP",
        ["LookupTitle"] = "DEVICE IDENTITY & REPLACEMENT BATTERY LOOKUP",
        ["CopyField"] = "Copy field",
        ["CopyAll"] = "Copy all",
        ["SearchGoogle"] = "🔍 Search Google",
        ["OverallScore"] = "Overall score",
        ["LiveChartTitle"] = "Live power draw / charge rate (W)",
        ["FooterReady"] = "Ready • Live refresh every 3 s • Closing minimizes to tray",
        ["LastUpdated"] = "Last updated",

        ["AcSource"] = "AC Adapter",
        ["DcSource"] = "On Battery",
        ["DemoAc"] = "DEMO • AC Adapter",
        ["DemoDc"] = "DEMO • Battery",
        ["NoBattery"] = "No battery",
        ["HealthSub"] = "Health",
        ["BatterySub"] = "Battery",
        ["WearPrefix"] = "Wear",
        ["CyclesPrefix"] = "Cycle count",
        ["CyclesNA"] = "unavailable",
        ["SamplesPrefix"] = "Samples",
        ["PlanPrefix"] = "Plan",
        ["DevicePrefix"] = "Device",
        ["BatteryPrefix"] = "Battery",
        ["OpenHtmlReport"] = "Generate & open HTML report",
        ["CopyShort"] = "Copy",

        ["TrayOpen"] = "Open Battery Health Monitor",
        ["TrayRefresh"] = "Refresh stats",
        ["TrayCopyModel"] = "Copy battery model",
        ["TraySearch"] = "Search replacement on Google",
        ["TrayExit"] = "Exit",
        ["TrayHintTitle"] = "Battery Health Monitor",
        ["TrayHintText"] = "Running in the system tray. Hover over the icon to view live battery status."
    };
}
