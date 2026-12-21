using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BatteryHealthMonitor.Services;

public sealed class LanguageOption
{
    public string Code { get; set; } = "en";
    public string Label { get; set; } = "EN";
    public string DisplayName { get; set; } = "English";
    public override string ToString() => $"{Label} — {DisplayName}";
}

public static class LocalizationService
{
    public static readonly List<LanguageOption> SupportedLanguages = new()
    {
        new() { Code = "en", Label = "EN", DisplayName = "English" },
        new() { Code = "pl", Label = "PL", DisplayName = "Polski" },
        new() { Code = "de", Label = "DE", DisplayName = "Deutsch" },
        new() { Code = "fr", Label = "FR", DisplayName = "Français" },
        new() { Code = "it", Label = "IT", DisplayName = "Italiano" },
        new() { Code = "es", Label = "ES", DisplayName = "Español" },
        new() { Code = "nl", Label = "NL", DisplayName = "Nederlands" },
        new() { Code = "pt", Label = "PT", DisplayName = "Português" },
        new() { Code = "cs", Label = "CS", DisplayName = "Čeština" },
        new() { Code = "uk", Label = "UK", DisplayName = "Українська" }
    };

    public static string CurrentCode { get; private set; } = DetectOsLanguageCode();

    public static bool IsEnglish => CurrentCode == "en";

    public static event Action? LanguageChanged;

    static LocalizationService()
    {
        LoadExternalLanguageFiles();
    }

    /// <summary>
    /// Loads optional contributor-provided UTF-8 key=value language files from a "lang" folder next to the exe.
    /// File format: first optional comment "# Name: Svenska", then "Key=Value" lines.
    /// Example: lang/sv.lang -> automatically appears in the language dropdown!
    /// </summary>
    public static void LoadExternalLanguageFiles()
    {
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string langDir = System.IO.Path.Combine(baseDir, "lang");
            if (!System.IO.Directory.Exists(langDir))
                return;

            foreach (string file in System.IO.Directory.GetFiles(langDir, "*.lang"))
            {
                string code = System.IO.Path.GetFileNameWithoutExtension(file).Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(code)) continue;

                string displayName = code.ToUpperInvariant();
                if (!Translations.TryGetValue(code, out var dict))
                {
                    dict = new Dictionary<string, string>();
                    Translations[code] = dict;
                }

                foreach (string rawLine in System.IO.File.ReadAllLines(file, System.Text.Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0) continue;
                    if (line.StartsWith("# Name:", StringComparison.OrdinalIgnoreCase))
                    {
                        displayName = line.Substring(7).Trim();
                        continue;
                    }
                    if (line.StartsWith("#")) continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    if (!string.IsNullOrEmpty(key))
                        dict[key] = val;
                }

                if (!SupportedLanguages.Any(l => l.Code == code))
                {
                    SupportedLanguages.Add(new LanguageOption
                    {
                        Code = code,
                        Label = code.ToUpperInvariant(),
                        DisplayName = displayName
                    });
                }
            }
        }
        catch
        {
            // Ignore malformed external language files safely
        }
    }

    public static string DetectOsLanguageCode()
    {
        try
        {
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            if (SupportedLanguages.Any(l => l.Code == iso))
                return iso;
        }
        catch { }
        return "en";
    }

    public static void SetLanguage(string code)
    {
        code = (code ?? "en").ToLowerInvariant();
        if (!SupportedLanguages.Any(l => l.Code == code))
            code = "en";
        if (CurrentCode == code) return;
        CurrentCode = code;
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        if (Translations.TryGetValue(CurrentCode, out var dict) && dict.TryGetValue(key, out string? val))
            return val;
        if (Translations["en"].TryGetValue(key, out string? enVal))
            return enVal;
        return key;
    }

    public static string FormatDuration(TimeSpan span)
    {
        if (span <= TimeSpan.Zero || span.TotalHours > 999)
            return "—";
        int h = (int)span.TotalHours;
        int m = span.Minutes;
        string hUnit = T("HourShort");
        string mUnit = T("MinShort");
        return h > 0 ? $"{h} {hUnit} {m} {mUnit}" : $"{Math.Max(1, m)} {mUnit}";
    }

    public static string TranslatePowerState(bool isCritical, bool isCharging, bool isDischarging, bool isPowerOnline)
    {
        if (isCritical) return T("StateCritical");
        if (isCharging) return T("StateCharging");
        if (isDischarging) return T("StateDischarging");
        if (isPowerOnline) return T("StatePluggedIn");
        return T("StateIdle");
    }

    public static string TranslateGrade(double health)
    {
        if (health >= 90) return T("GradeExcellent");
        if (health >= 80) return T("GradeVeryGood");
        if (health >= 70) return T("GradeGood");
        if (health >= 55) return T("GradeFair");
        return T("GradeReplace");
    }

    public static string FormatAssessmentSummary(double health, double wear, double fullWh, double designWh, double gainPct)
    {
        string baseMsg;
        if (health >= 90)
            baseMsg = string.Format(T("SumExcellent"), health, wear);
        else if (health >= 80)
            baseMsg = string.Format(T("SumVeryGood"), health, wear);
        else if (health >= 70)
            baseMsg = string.Format(T("SumGood"), wear);
        else if (health >= 55)
            baseMsg = string.Format(T("SumFair"), wear);
        else
            baseMsg = string.Format(T("SumReplace"), wear);

        if (gainPct >= 1.0)
            baseMsg += " " + string.Format(T("SumNewGain"), designWh, fullWh, gainPct);

        return baseMsg;
    }

    private static readonly Dictionary<string, Dictionary<string, string>> Translations = new()
    {
        ["en"] = new()
        {
            ["AppTitle"] = "Battery Health Monitor",
            ["WindowTitle"] = "Battery Health Monitor — Windows",
            ["DemoOn"] = "Exit Demo",
            ["DemoOff"] = "Demo Mode",
            ["ExportCsv"] = "Export CSV",
            ["ToTray"] = "To Tray",
            ["Refresh"] = "↻ Refresh",
            ["BannerReturnLive"] = "Back to live data",
            ["BannerEnableDemo"] = "Enable Demo Mode",
            ["BannerDemoActive"] = "Demo mode active — showing realistic sample data.",
            ["BannerNoBattery"] = "No physical battery detected in this device. You can enable Demo mode to preview charts and forecasts.",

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
            ["LiveChartLegend"] = "Power (W)",
            ["FooterReady"] = "Ready • Live refresh every 3 s • Closing minimizes to tray",
            ["LastUpdated"] = "Last updated",
            ["AuthorPrefix"] = "Author",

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
            ["VoltagePrefix"] = "Voltage",
            ["TempPrefix"] = "Temp",
            ["NoSensor"] = "no sensor",
            ["ManufacturerPrefix"] = "Maker",
            ["CompatPrefix"] = "From compatibility DB",
            ["AtLoadPrefix"] = "At",
            ["LoadSuffix"] = "load",
            ["GainFromTo"] = "From {0:0.0} to {1:0.0} Wh (+{2:0.#}% longer with new)",
            ["FullCapacityNote"] = "Virtually full design capacity",
            ["SearchKeyword"] = "replacement battery",
            ["FullWord"] = "Full",
            ["PluggedInWord"] = "Plugged in",
            ["NotDischarging"] = "Not actively discharging",
            ["CcCvNote"] = "Including CC/CV taper",
            ["HourShort"] = "h",
            ["MinShort"] = "min",
            ["Calculating"] = "Calculating...",
            ["AcLine"] = "AC Power",

            ["StateCritical"] = "Critical level",
            ["StateCharging"] = "Charging",
            ["StateDischarging"] = "Discharging",
            ["StatePluggedIn"] = "Plugged in (full / idle)",
            ["StateIdle"] = "Idle",

            ["GradeExcellent"] = "Excellent",
            ["GradeVeryGood"] = "Very good",
            ["GradeGood"] = "Good",
            ["GradeFair"] = "Fair",
            ["GradeReplace"] = "Replace soon",

            ["SumExcellent"] = "Battery is in excellent condition ({0:0.0}% original capacity). Wear is only {1:0.0}%.",
            ["SumVeryGood"] = "Battery retains {0:0.0}% of design capacity. Normal wear ({1:0.0}%).",
            ["SumGood"] = "Moderate wear ({0:0.0}%). Battery runtime is noticeably shorter than when new.",
            ["SumFair"] = "Significant wear ({0:0.0}%). Consider replacing the battery soon.",
            ["SumReplace"] = "Critically high wear ({0:0.0}%). Battery replacement is recommended.",
            ["SumNewGain"] = "A new battery ({0:0.0} Wh vs {1:0.0} Wh) would last ~{2:0.#}% longer than now.",

            ["TrayOpen"] = "Open Battery Health Monitor",
            ["TrayRefresh"] = "Refresh stats",
            ["TrayCopyModel"] = "Copy battery model",
            ["TraySearch"] = "Search replacement on Google",
            ["TrayExit"] = "Exit",
            ["TrayHintTitle"] = "Battery Health Monitor",
            ["TrayHintText"] = "Running in the system tray. Hover over the icon for live status."
        },
        ["pl"] = new()
        {
            ["AppTitle"] = "Monitor Zdrowia Baterii",
            ["WindowTitle"] = "Monitor Zdrowia Baterii — Windows",
            ["DemoOn"] = "Wyłącz Demo",
            ["DemoOff"] = "Tryb Demo",
            ["ExportCsv"] = "Eksport CSV",
            ["ToTray"] = "Do zasobnika",
            ["Refresh"] = "↻ Odśwież",
            ["BannerReturnLive"] = "Wróć do danych na żywo",
            ["BannerEnableDemo"] = "Włącz tryb Demo",
            ["BannerDemoActive"] = "Tryb demonstracyjny aktywny — wyświetlane są realistyczne dane przykładowe.",
            ["BannerNoBattery"] = "Nie wykryto fizycznej baterii w tym urządzeniu. Możesz włączyć Tryb Demo, aby zobaczyć wykresy i prognozy.",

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
            ["LiveChartLegend"] = "Moc (W)",
            ["FooterReady"] = "Gotowy • Odświeżanie co 3 s • Zamknięcie okna minimalizuje do zasobnika",
            ["LastUpdated"] = "Ostatnia aktualizacja",
            ["AuthorPrefix"] = "Autor",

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
            ["VoltagePrefix"] = "Napięcie",
            ["TempPrefix"] = "Temp.",
            ["NoSensor"] = "brak czujnika",
            ["ManufacturerPrefix"] = "Producent",
            ["CompatPrefix"] = "Z bazy zgodności",
            ["AtLoadPrefix"] = "Przy obciążeniu",
            ["LoadSuffix"] = "",
            ["GainFromTo"] = "Z {0:0.0} na {1:0.0} Wh (+{2:0.#}% dłużej z nową)",
            ["FullCapacityNote"] = "Praktycznie pełna pojemność projektowa",
            ["SearchKeyword"] = "bateria zamiennik",
            ["FullWord"] = "Naładowano",
            ["PluggedInWord"] = "Podłączona",
            ["NotDischarging"] = "Brak aktywnego rozładowywania",
            ["CcCvNote"] = "Z uwzględnieniem spowolnienia CC/CV",
            ["HourShort"] = "godz.",
            ["MinShort"] = "min",
            ["Calculating"] = "Obliczanie...",
            ["AcLine"] = "Zasilanie sieciowe",

            ["StateCritical"] = "Krytycznie niski poziom",
            ["StateCharging"] = "Ładowanie",
            ["StateDischarging"] = "Rozładowywanie",
            ["StatePluggedIn"] = "Podłączona (pełna / bezczynna)",
            ["StateIdle"] = "Bezczynna",

            ["GradeExcellent"] = "Doskonała",
            ["GradeVeryGood"] = "Bardzo dobra",
            ["GradeGood"] = "Dobra",
            ["GradeFair"] = "Średnia",
            ["GradeReplace"] = "Wymaga wymiany",

            ["SumExcellent"] = "Bateria jest w znakomitej kondycji ({0:0.0}% pierwotnej pojemności). Zużycie wynosi zaledwie {1:0.0}%.",
            ["SumVeryGood"] = "Bateria zachowała {0:0.0}% pojemności projektowej. Normalne zużycie eksploatacyjne ({1:0.0}%).",
            ["SumGood"] = "Widoczne umiarkowane zużycie ({0:0.0}%). Czas pracy na baterii jest odczuwalnie krótszy niż w nowym urządzeniu.",
            ["SumFair"] = "Znaczne zużycie ({0:0.0}%). Warto rozważyć wymianę baterii w najbliższych miesiącach.",
            ["SumReplace"] = "Krytycznie wysokie zużycie ({0:0.0}%). Zalecana wymiana baterii.",
            ["SumNewGain"] = "Nowa bateria ({0:0.0} Wh zamiast {1:0.0} Wh) działałaby o ok. {2:0.#}% dłużej niż teraz.",

            ["TrayOpen"] = "Otwórz Monitor Zdrowia Baterii",
            ["TrayRefresh"] = "Odśwież statystyki",
            ["TrayCopyModel"] = "Kopiuj model baterii",
            ["TraySearch"] = "Szukaj zamiennika w Google",
            ["TrayExit"] = "Zakończ",
            ["TrayHintTitle"] = "Monitor Zdrowia Baterii",
            ["TrayHintText"] = "Aplikacja działa w zasobniku systemowym. Najedź myszką na ikonę, aby zobaczyć stan."
        },
        ["de"] = new()
        {
            ["AppTitle"] = "Akku-Gesundheitsmonitor",
            ["WindowTitle"] = "Akku-Gesundheitsmonitor — Windows",
            ["DemoOn"] = "Demo aus",
            ["DemoOff"] = "Demo-Modus",
            ["ExportCsv"] = "CSV export.",
            ["ToTray"] = "In Tray",
            ["Refresh"] = "↻ Aktual.",
            ["BannerReturnLive"] = "Zu Live-Daten",
            ["BannerEnableDemo"] = "Demo aktivieren",
            ["TabOverview"] = "Übersicht",
            ["TabRuntime"] = "Laufzeit & Prognose",
            ["TabHistory"] = "Verlauf & Bericht",
            ["TabDetails"] = "Details & Energie",
            ["TabTips"] = "Tipps & Diagnose",
            ["HealthTitle"] = "AKKU-ZUSTAND",
            ["ChargeTitle"] = "LADESTAND",
            ["WearTitle"] = "AKKU-VERSCHLEISS",
            ["RuntimeTitle"] = "GESCHÄTZTE LAUFZEIT",
            ["TimeToFullTitle"] = "ZEIT BIS VOLL",
            ["AcTitle"] = "NETZBETRIEB (AC)",
            ["CapacityTitle"] = "MAX. / DESIGN-KAPAZITÄT",
            ["PowerVoltTempTitle"] = "LEISTUNG / SPANNUNG / TEMP.",
            ["LookupTitle"] = "GERÄTE-ID & ERSATZAKKU-SUCHE",
            ["CopyField"] = "Kopieren",
            ["CopyAll"] = "Alles kop.",
            ["SearchGoogle"] = "🔍 Google-Suche",
            ["OverallScore"] = "Gesamtbewertung",
            ["LiveChartTitle"] = "Aktuelle Leistungsaufnahme / Ladung (W)",
            ["LiveChartLegend"] = "Leistung (W)",
            ["FooterReady"] = "Bereit • Aktualisierung alle 3 s • Schließen minimiert in den Tray",
            ["LastUpdated"] = "Zuletzt aktualisiert",
            ["AuthorPrefix"] = "Autor",
            ["AcSource"] = "Netzteil (AC)",
            ["DcSource"] = "Akkubetrieb",
            ["DemoAc"] = "DEMO • Netzteil",
            ["DemoDc"] = "DEMO • Akku",
            ["NoBattery"] = "Kein Akku",
            ["HealthSub"] = "Zustand",
            ["BatterySub"] = "Akku",
            ["WearPrefix"] = "Verschleiß",
            ["CyclesPrefix"] = "Ladezyklen",
            ["CyclesNA"] = "nicht verfügbar",
            ["SamplesPrefix"] = "Messpunkte",
            ["PlanPrefix"] = "Plan",
            ["DevicePrefix"] = "Gerät",
            ["BatteryPrefix"] = "Akku",
            ["VoltagePrefix"] = "Spannung",
            ["TempPrefix"] = "Temp.",
            ["NoSensor"] = "kein Sensor",
            ["ManufacturerPrefix"] = "Hersteller",
            ["CompatPrefix"] = "Kompatibilitätsdatenbank",
            ["AtLoadPrefix"] = "Bei",
            ["LoadSuffix"] = "Last",
            ["GainFromTo"] = "Von {0:0.0} auf {1:0.0} Wh (+{2:0.#}% länger mit neuem)",
            ["FullCapacityNote"] = "Nahezu volle Design-Kapazität",
            ["SearchKeyword"] = "Ersatzakku",
            ["HourShort"] = "Std.",
            ["MinShort"] = "Min.",
            ["StateCritical"] = "Kritisch niedrig",
            ["StateCharging"] = "Lädt",
            ["StateDischarging"] = "Entlädt",
            ["StatePluggedIn"] = "Angeschlossen (voll)",
            ["StateIdle"] = "Inaktiv",
            ["GradeExcellent"] = "Ausgezeichnet",
            ["GradeVeryGood"] = "Sehr gut",
            ["GradeGood"] = "Gut",
            ["GradeFair"] = "Befriedigend",
            ["GradeReplace"] = "Bald ersetzen",
            ["SumExcellent"] = "Der Akku ist in hervorragendem Zustand ({0:0.0}%). Verschleiß nur {1:0.0}%.",
            ["SumVeryGood"] = "Der Akku behält {0:0.0}% der Design-Kapazität. Normaler Verschleiß ({1:0.0}%).",
            ["SumGood"] = "Mäßiger Verschleiß ({0:0.0}%). Die Laufzeit ist spürbar kürzer als im Neuzustand.",
            ["SumFair"] = "Erheblicher Verschleiß ({0:0.0}%). Ein baldiger Austausch sollte erwogen werden.",
            ["SumReplace"] = "Kritischer Verschleiß ({0:0.0}%). Ein Akkutausch wird empfohlen.",
            ["SumNewGain"] = "Ein neuer Akku ({0:0.0} Wh statt {1:0.0} Wh) hielte ca. {2:0.#}% länger.",
            ["TrayOpen"] = "Akku-Gesundheitsmonitor öffnen",
            ["TrayRefresh"] = "Jetzt aktualisieren",
            ["TrayCopyModel"] = "Akkumodell kopieren",
            ["TraySearch"] = "Ersatzakku auf Google suchen",
            ["TrayExit"] = "Beenden"
        },
        ["fr"] = new()
        {
            ["AppTitle"] = "Moniteur de Batterie",
            ["WindowTitle"] = "Moniteur de Batterie — Windows",
            ["DemoOn"] = "Quitter démo",
            ["DemoOff"] = "Mode démo",
            ["ExportCsv"] = "Export CSV",
            ["ToTray"] = "Vers tray",
            ["Refresh"] = "↻ Actualiser",
            ["TabOverview"] = "Aperçu",
            ["TabRuntime"] = "Autonomie & Prévisions",
            ["TabHistory"] = "Historique & Rapport",
            ["TabDetails"] = "Détails & Alimentation",
            ["TabTips"] = "Conseils & Diagnostic",
            ["HealthTitle"] = "SANTÉ BATTERIE",
            ["ChargeTitle"] = "NIVEAU DE CHARGE",
            ["WearTitle"] = "USURE BATTERIE",
            ["RuntimeTitle"] = "AUTONOMIE ESTIMÉE",
            ["TimeToFullTitle"] = "TEMPS DE CHARGE",
            ["AcTitle"] = "SECTEUR CONNECTÉ (AC)",
            ["CapacityTitle"] = "CAPACITÉ MAX / DESIGN",
            ["PowerVoltTempTitle"] = "PUISSANCE / TENSION / TEMP.",
            ["LookupTitle"] = "IDENTIFICATION & RECHERCHE DE BATTERIE",
            ["CopyField"] = "Copier",
            ["CopyAll"] = "Tout copier",
            ["SearchGoogle"] = "🔍 Rechercher Google",
            ["OverallScore"] = "Score global",
            ["LiveChartTitle"] = "Puissance / charge en temps réel (W)",
            ["LiveChartLegend"] = "Puissance (W)",
            ["FooterReady"] = "Prêt • Actualisation 3 s • Fermer réduit dans la zone de notification",
            ["LastUpdated"] = "Mis à jour",
            ["AuthorPrefix"] = "Auteur",
            ["AcSource"] = "Secteur AC",
            ["DcSource"] = "Sur batterie",
            ["DemoAc"] = "DÉMO • Secteur",
            ["DemoDc"] = "DÉMO • Batterie",
            ["HealthSub"] = "Santé",
            ["BatterySub"] = "Batterie",
            ["WearPrefix"] = "Usure",
            ["CyclesPrefix"] = "Cycles",
            ["CyclesNA"] = "indisponible",
            ["SamplesPrefix"] = "Échantillons",
            ["PlanPrefix"] = "Mode",
            ["DevicePrefix"] = "Appareil",
            ["BatteryPrefix"] = "Batterie",
            ["VoltagePrefix"] = "Tension",
            ["TempPrefix"] = "Temp.",
            ["NoSensor"] = "aucun capteur",
            ["ManufacturerPrefix"] = "Fabricant",
            ["CompatPrefix"] = "Base de compatibilité",
            ["AtLoadPrefix"] = "À",
            ["LoadSuffix"] = "de charge",
            ["GainFromTo"] = "De {0:0.0} à {1:0.0} Wh (+{2:0.#}% plus long neuve)",
            ["SearchKeyword"] = "batterie remplacement",
            ["HourShort"] = "h",
            ["MinShort"] = "min",
            ["StateCharging"] = "En charge",
            ["StateDischarging"] = "Décharge",
            ["StatePluggedIn"] = "Branchée (pleine)",
            ["StateIdle"] = "Inactive",
            ["GradeExcellent"] = "Excellente",
            ["GradeVeryGood"] = "Très bonne",
            ["GradeGood"] = "Bonne",
            ["GradeFair"] = "Moyenne",
            ["GradeReplace"] = "À remplacer",
            ["SumExcellent"] = "Batterie en excellent état ({0:0.0}%). Usure de {1:0.0}%.",
            ["SumVeryGood"] = "La batterie conserve {0:0.0}% de sa capacité. Usure normale ({1:0.0}%).",
            ["SumGood"] = "Usure modérée ({0:0.0}%). Autonomie réduite par rapport au neuf.",
            ["SumFair"] = "Usure importante ({0:0.0}%). Pensez à remplacer la batterie.",
            ["SumReplace"] = "Usure critique ({0:0.0}%). Remplacement recommandé.",
            ["SumNewGain"] = "Une batterie neuve ({0:0.0} Wh vs {1:0.0} Wh) durerait ~{2:0.#}% plus longtemps."
        },
        ["it"] = new()
        {
            ["AppTitle"] = "Monitor Batteria",
            ["WindowTitle"] = "Monitor Batteria — Windows",
            ["DemoOn"] = "Esci Demo",
            ["DemoOff"] = "Modalità Demo",
            ["ExportCsv"] = "Esporta CSV",
            ["ToTray"] = "Nel tray",
            ["Refresh"] = "↻ Aggiorna",
            ["TabOverview"] = "Panoramica",
            ["TabRuntime"] = "Autonomia & Previsioni",
            ["TabHistory"] = "Cronologia & Report",
            ["TabDetails"] = "Dettagli & Energia",
            ["TabTips"] = "Consigli & Diagnostica",
            ["HealthTitle"] = "SALUTE BATTERIA",
            ["ChargeTitle"] = "LIVELLO DI CARICA",
            ["WearTitle"] = "USURA BATTERIA",
            ["RuntimeTitle"] = "AUTONOMIA STIMATA",
            ["CapacityTitle"] = "CAPACITÀ MAX / PROGETTO",
            ["PowerVoltTempTitle"] = "POTENZA / TENSIONE / TEMP.",
            ["LookupTitle"] = "IDENTITÀ & RICERCA BATTERIA DI RICAMBIO",
            ["CopyField"] = "Copia campo",
            ["CopyAll"] = "Copia tutto",
            ["SearchGoogle"] = "🔍 Cerca su Google",
            ["OverallScore"] = "Punteggio",
            ["LiveChartTitle"] = "Potenza / ricarica in tempo reale (W)",
            ["LiveChartLegend"] = "Potenza (W)",
            ["FooterReady"] = "Pronto • Aggiornamento ogni 3 s",
            ["LastUpdated"] = "Ultimo aggiornamento",
            ["AuthorPrefix"] = "Autore",
            ["AcSource"] = "Alimentatore AC",
            ["DcSource"] = "A batteria",
            ["HealthSub"] = "Salute",
            ["BatterySub"] = "Batteria",
            ["WearPrefix"] = "Usura",
            ["CyclesPrefix"] = "Cicli",
            ["CyclesNA"] = "non disponibile",
            ["SamplesPrefix"] = "Campioni",
            ["DevicePrefix"] = "Dispositivo",
            ["BatteryPrefix"] = "Batteria",
            ["VoltagePrefix"] = "Tensione",
            ["NoSensor"] = "nessun sensore",
            ["ManufacturerPrefix"] = "Produttore",
            ["CompatPrefix"] = "Da db compatibilità",
            ["GainFromTo"] = "Da {0:0.0} a {1:0.0} Wh (+{2:0.#}% con nuova)",
            ["SearchKeyword"] = "batteria ricambio",
            ["StateCharging"] = "In carica",
            ["StateDischarging"] = "In scarica",
            ["StatePluggedIn"] = "Collegata (piena)",
            ["GradeExcellent"] = "Eccellente",
            ["GradeVeryGood"] = "Molto buona",
            ["GradeGood"] = "Buona",
            ["GradeFair"] = "Discreta",
            ["GradeReplace"] = "Da sostituire",
            ["SumGood"] = "Usura moderata ({0:0.0}%). Autonomia ridotta rispetto al nuovo.",
            ["SumNewGain"] = "Una batteria nuova ({0:0.0} Wh vs {1:0.0} Wh) durerebbe ~{2:0.#}% in più."
        },
        ["es"] = new()
        {
            ["AppTitle"] = "Monitor de Batería",
            ["WindowTitle"] = "Monitor de Batería — Windows",
            ["DemoOn"] = "Salir Demo",
            ["DemoOff"] = "Modo Demo",
            ["ExportCsv"] = "Exportar CSV",
            ["ToTray"] = "A bandeja",
            ["Refresh"] = "↻ Actualizar",
            ["TabOverview"] = "Resumen",
            ["TabRuntime"] = "Autonomía & Previsión",
            ["TabHistory"] = "Historial & Informe",
            ["TabDetails"] = "Detalles & Energía",
            ["TabTips"] = "Consejos & Diagnóstico",
            ["HealthTitle"] = "SALUD DE BATERÍA",
            ["ChargeTitle"] = "NIVEL DE CARGA",
            ["WearTitle"] = "DESGASTE",
            ["RuntimeTitle"] = "AUTONOMÍA ESTIMADA",
            ["CapacityTitle"] = "CAPACIDAD MÁX / DISEÑO",
            ["PowerVoltTempTitle"] = "POTENCIA / VOLTAJE / TEMP.",
            ["LookupTitle"] = "IDENTIDAD Y BÚSQUEDA DE REEMPLAZO",
            ["CopyField"] = "Copiar",
            ["CopyAll"] = "Copiar todo",
            ["SearchGoogle"] = "🔍 Buscar en Google",
            ["OverallScore"] = "Puntuación",
            ["LiveChartTitle"] = "Consumo / carga en tiempo real (W)",
            ["LiveChartLegend"] = "Potencia (W)",
            ["FooterReady"] = "Listo • Actualización cada 3 s",
            ["LastUpdated"] = "Actualizado",
            ["AuthorPrefix"] = "Autor",
            ["AcSource"] = "Cargador AC",
            ["DcSource"] = "En batería",
            ["HealthSub"] = "Salud",
            ["BatterySub"] = "Batería",
            ["WearPrefix"] = "Desgaste",
            ["CyclesPrefix"] = "Ciclos",
            ["CyclesNA"] = "no disponible",
            ["SamplesPrefix"] = "Muestras",
            ["DevicePrefix"] = "Equipo",
            ["BatteryPrefix"] = "Batería",
            ["VoltagePrefix"] = "Voltaje",
            ["NoSensor"] = "sin sensor",
            ["ManufacturerPrefix"] = "Fabricante",
            ["CompatPrefix"] = "Base de compatibilidad",
            ["GainFromTo"] = "De {0:0.0} a {1:0.0} Wh (+{2:0.#}% con nueva)",
            ["SearchKeyword"] = "bateria repuesto",
            ["StateCharging"] = "Cargando",
            ["StateDischarging"] = "Descargando",
            ["GradeExcellent"] = "Excelente",
            ["GradeVeryGood"] = "Muy buena",
            ["GradeGood"] = "Buena",
            ["GradeFair"] = "Regular",
            ["GradeReplace"] = "Reemplazar",
            ["SumGood"] = "Desgaste moderado ({0:0.0}%). Autonomía menor que cuando era nueva.",
            ["SumNewGain"] = "Una batería nueva ({0:0.0} Wh vs {1:0.0} Wh) duraría ~{2:0.#}% más."
        },
        ["nl"] = new()
        {
            ["AppTitle"] = "Batterij Statusmonitor",
            ["WindowTitle"] = "Batterij Statusmonitor — Windows",
            ["DemoOff"] = "Demo",
            ["DemoOn"] = "Demo uit",
            ["ExportCsv"] = "CSV-export",
            ["ToTray"] = "Naar tray",
            ["Refresh"] = "↻ Vernieuw",
            ["TabOverview"] = "Overzicht",
            ["TabRuntime"] = "Looptijd & Prognose",
            ["TabHistory"] = "Geschiedenis",
            ["TabDetails"] = "Details & Energie",
            ["TabTips"] = "Tips & Diagnose",
            ["HealthTitle"] = "BATTERIJGEZONDHEID",
            ["ChargeTitle"] = "LAADNIVEAU",
            ["WearTitle"] = "SLIJTAGE",
            ["RuntimeTitle"] = "GESCHATTE LOOPTIJD",
            ["CapacityTitle"] = "MAX / ONTWERPCAPACITEIT",
            ["PowerVoltTempTitle"] = "VERMOGEN / SPANNING / TEMP.",
            ["LookupTitle"] = "APPARAAT & VERVANGENDE BATTERIJ",
            ["CopyField"] = "Kopieer",
            ["CopyAll"] = "Alles kop.",
            ["SearchGoogle"] = "🔍 Zoek Google",
            ["OverallScore"] = "Totaalscore",
            ["LiveChartTitle"] = "Live vermogen / lading (W)",
            ["LiveChartLegend"] = "Vermogen (W)",
            ["LastUpdated"] = "Bijgewerkt",
            ["AuthorPrefix"] = "Auteur",
            ["HealthSub"] = "Gezondheid",
            ["BatterySub"] = "Batterij",
            ["WearPrefix"] = "Slijtage",
            ["StateCharging"] = "Opladen",
            ["StateDischarging"] = "Ontladen",
            ["GradeGood"] = "Goed",
            ["SearchKeyword"] = "vervangende batterij",
            ["SumGood"] = "Matige slijtage ({0:0.0}%). Looptijd is merkbaar korter dan nieuw.",
            ["SumNewGain"] = "Een nieuwe batterij ({0:0.0} Wh vs {1:0.0} Wh) gaat ~{2:0.#}% langer mee."
        },
        ["pt"] = new()
        {
            ["AppTitle"] = "Monitor de Bateria",
            ["WindowTitle"] = "Monitor de Bateria — Windows",
            ["DemoOff"] = "Modo Demo",
            ["DemoOn"] = "Sair Demo",
            ["ExportCsv"] = "Exportar CSV",
            ["ToTray"] = "Bandeja",
            ["Refresh"] = "↻ Atualizar",
            ["TabOverview"] = "Visão Geral",
            ["TabRuntime"] = "Autonomia & Previsão",
            ["TabHistory"] = "Histórico & Relatório",
            ["TabDetails"] = "Detalhes & Energia",
            ["TabTips"] = "Dicas & Diagnóstico",
            ["HealthTitle"] = "SAÚDE DA BATERIA",
            ["ChargeTitle"] = "NÍVEL DE CARGA",
            ["WearTitle"] = "DESGASTE",
            ["RuntimeTitle"] = "AUTONOMIA ESTIMADA",
            ["CapacityTitle"] = "CAPACIDADE MÁX / PROJETO",
            ["PowerVoltTempTitle"] = "POTÊNCIA / TENSÃO / TEMP.",
            ["LookupTitle"] = "IDENTIDADE & BUSCA DE SUBSTITUIÇÃO",
            ["CopyField"] = "Copiar",
            ["CopyAll"] = "Copiar tudo",
            ["SearchGoogle"] = "🔍 Pesquisar Google",
            ["OverallScore"] = "Pontuação",
            ["LiveChartTitle"] = "Potência / carga em tempo real (W)",
            ["LiveChartLegend"] = "Potência (W)",
            ["LastUpdated"] = "Atualizado",
            ["AuthorPrefix"] = "Autor",
            ["HealthSub"] = "Saúde",
            ["BatterySub"] = "Bateria",
            ["WearPrefix"] = "Desgaste",
            ["StateCharging"] = "Carregando",
            ["StateDischarging"] = "Descarregando",
            ["GradeGood"] = "Boa",
            ["SearchKeyword"] = "bateria reposição",
            ["SumGood"] = "Desgaste moderado ({0:0.0}%). Autonomia menor que nova.",
            ["SumNewGain"] = "Uma bateria nova ({0:0.0} Wh vs {1:0.0} Wh) duraria ~{2:0.#}% mais."
        },
        ["cs"] = new()
        {
            ["AppTitle"] = "Monitor Zdraví Baterie",
            ["WindowTitle"] = "Monitor Zdraví Baterie — Windows",
            ["DemoOff"] = "Demo režim",
            ["DemoOn"] = "Vypnout Demo",
            ["ExportCsv"] = "Export CSV",
            ["ToTray"] = "Do lišty",
            ["Refresh"] = "↻ Obnovit",
            ["TabOverview"] = "Přehled",
            ["TabRuntime"] = "Výdrž & Prognóza",
            ["TabHistory"] = "Historie & Zpráva",
            ["TabDetails"] = "Podrobnosti & Napájení",
            ["TabTips"] = "Tipy & Diagnostika",
            ["HealthTitle"] = "ZDRAVÍ BATERIE",
            ["ChargeTitle"] = "ÚROVEŇ NABITÍ",
            ["WearTitle"] = "OPOTŘEBENÍ BATERIE",
            ["RuntimeTitle"] = "ODHADOVANÁ VÝDRŽ",
            ["CapacityTitle"] = "MAX. / NÁVRHOVÁ KAPACITA",
            ["PowerVoltTempTitle"] = "VÝKON / NAPĚTÍ / TEPLOTA",
            ["LookupTitle"] = "IDENTIFIKACE & HLEDÁNÍ NÁHRADY",
            ["CopyField"] = "Kopírovat",
            ["CopyAll"] = "Kopírovat vše",
            ["SearchGoogle"] = "🔍 Hledat na Google",
            ["OverallScore"] = "Celkové hodnocení",
            ["LiveChartTitle"] = "Aktuální příkon / nabíjení (W)",
            ["LiveChartLegend"] = "Výkon (W)",
            ["LastUpdated"] = "Aktualizováno",
            ["AuthorPrefix"] = "Autor",
            ["HealthSub"] = "Zdraví",
            ["BatterySub"] = "Baterie",
            ["WearPrefix"] = "Opotřebení",
            ["StateCharging"] = "Nabíjení",
            ["StateDischarging"] = "Vybíjení",
            ["GradeGood"] = "Dobrá",
            ["SearchKeyword"] = "náhradní baterie",
            ["HourShort"] = "hod",
            ["MinShort"] = "min",
            ["SumGood"] = "Mírné opotřebení ({0:0.0}%). Výdrž je kratší než u nové baterie.",
            ["SumNewGain"] = "Nová baterie ({0:0.0} Wh místo {1:0.0} Wh) by vydržela o ~{2:0.#}% déle."
        },
        ["uk"] = new()
        {
            ["AppTitle"] = "Монітор Здоров'я Батареї",
            ["WindowTitle"] = "Монітор Здоров'я Батареї — Windows",
            ["DemoOff"] = "Демо-режим",
            ["DemoOn"] = "Вимк. Демо",
            ["ExportCsv"] = "Експорт CSV",
            ["ToTray"] = "У трей",
            ["Refresh"] = "↻ Оновити",
            ["TabOverview"] = "Огляд",
            ["TabRuntime"] = "Час роботи & Прогноз",
            ["TabHistory"] = "Історія & Звіт",
            ["TabDetails"] = "Деталі & Живлення",
            ["TabTips"] = "Поради & Діагностика",
            ["HealthTitle"] = "ЗДОРОВ'Я БАТАРЕЇ",
            ["ChargeTitle"] = "РІВЕНЬ ЗАРЯДУ",
            ["WearTitle"] = "ЗНОС БАТАРЕЇ",
            ["RuntimeTitle"] = "ОРІЄНТОВНИЙ ЧАС",
            ["CapacityTitle"] = "МАКС. / ПРОЄКТНА ЄМНІСТЬ",
            ["PowerVoltTempTitle"] = "ПОТУЖНІСТЬ / НАПРУГА / ТЕМП.",
            ["LookupTitle"] = "ІДЕНТИФІКАЦІЯ ТА ПОШУК ЗАМІНИ",
            ["CopyField"] = "Копіювати",
            ["CopyAll"] = "Копіювати все",
            ["SearchGoogle"] = "🔍 Шукати в Google",
            ["OverallScore"] = "Загальна оцінка",
            ["LiveChartTitle"] = "Споживання / заряд у реальному часі (W)",
            ["LiveChartLegend"] = "Потужність (W)",
            ["LastUpdated"] = "Оновлено",
            ["AuthorPrefix"] = "Автор",
            ["HealthSub"] = "Здоров'я",
            ["BatterySub"] = "Батарея",
            ["WearPrefix"] = "Знос",
            ["StateCharging"] = "Заряджання",
            ["StateDischarging"] = "Розряджання",
            ["GradeGood"] = "Добра",
            ["SearchKeyword"] = "акумулятор заміна",
            ["HourShort"] = "год",
            ["MinShort"] = "хв",
            ["SumGood"] = "Помірний знос ({0:0.0}%). Час роботи помітно менший, ніж у нової.",
            ["SumNewGain"] = "Нова батарея ({0:0.0} Wh замість {1:0.0} Wh) працювала б на ~{2:0.#}% довше."
        }
    };
}
