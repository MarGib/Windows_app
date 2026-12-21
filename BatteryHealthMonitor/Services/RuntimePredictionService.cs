using System;
using System.Collections.Generic;
using System.Linq;
using BatteryHealthMonitor.Models;

namespace BatteryHealthMonitor.Services;

public sealed class RuntimePredictionService
{
    private double _smoothedDischargeWatts;
    private double _smoothedChargeWatts;

    public HealthAssessment Evaluate(SystemPowerSummary summary, BatteryReportData report)
    {
        var assessment = new HealthAssessment();

        if (!summary.HasPhysicalBattery || summary.TotalDesignCapacityMwh == 0)
        {
            assessment.Score = 0;
            assessment.Grade = "Brak baterii";
            assessment.AccentHex = "#64748B";
            assessment.Summary = "System nie zgłasza fizycznej baterii. Podłącz laptop lub włącz tryb Demo, aby zobaczyć symulację statystyk i prognoz.";
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Info",
                Title = "Urządzenie zasilane wyłącznie z sieci",
                Description = "Ten komputer prawdopodobnie jest komputerem stacjonarnym lub maszyną wirtualną bez podłączonej baterii ACPI."
            });
            return assessment;
        }

        // Smooth live power rate (EWMA)
        double rawWatts = Math.Abs(summary.TotalRateMw) / 1000.0;
        if (rawWatts > 0.5)
        {
            if (summary.TotalRateMw < 0)
                _smoothedDischargeWatts = _smoothedDischargeWatts <= 0.1 ? rawWatts : _smoothedDischargeWatts * 0.72 + rawWatts * 0.28;
            else if (summary.TotalRateMw > 0)
                _smoothedChargeWatts = _smoothedChargeWatts <= 0.1 ? rawWatts : _smoothedChargeWatts * 0.72 + rawWatts * 0.28;
        }

        // 1. Health Score & Grade
        double health = summary.OverallHealthPercent;
        double wear = summary.OverallWearPercent;
        double score = Math.Clamp(health, 0.0, 100.0);

        // Slight penalty for very high cycle count or high temperature
        if (summary.MaxCycleCount > 800) score -= 5;
        else if (summary.MaxCycleCount > 500) score -= 2;

        if (summary.MaxTemperatureC.HasValue && summary.MaxTemperatureC > 45) score -= 4;

        score = Math.Clamp(score, 0, 100);
        assessment.Score = score;

        if (health >= 90)
        {
            assessment.Grade = "Doskonała";
            assessment.AccentHex = "#22C55E";
            assessment.Summary = $"Bateria jest w znakomitej kondycji ({health:0.0}% pierwotnej pojemności). Zużycie wynosi zaledwie {wear:0.0}%.";
        }
        else if (health >= 80)
        {
            assessment.Grade = "Bardzo dobra";
            assessment.AccentHex = "#10B981";
            assessment.Summary = $"Bateria zachowała {health:0.0}% pojemności projektowej. Normalne zużycie eksploatacyjne ({wear:0.0}%).";
        }
        else if (health >= 70)
        {
            assessment.Grade = "Dobra";
            assessment.AccentHex = "#F59E0B";
            assessment.Summary = $"Widoczne umiarkowane zużycie ({wear:0.0}%). Czas pracy na baterii jest odczuwalnie krótszy niż w nowym urządzeniu.";
        }
        else if (health >= 55)
        {
            assessment.Grade = "Średnia";
            assessment.AccentHex = "#F97316";
            assessment.Summary = $"Znaczne zużycie ({wear:0.0}%). Warto rozważyć wymianę baterii w ciągu najbliższych miesięcy.";
        }
        else
        {
            assessment.Grade = "Wymaga wymiany";
            assessment.AccentHex = "#EF4444";
            assessment.Summary = $"Krytycznie wysokie zużycie ({wear:0.0}%). Zalecana wymiana ogniw baterii dla bezpieczeństwa i pełnej mobilności.";
        }

        // 2. Runtime Predictions (Scenarios)
        double remWh = summary.TotalRemainingCapacityMwh / 1000.0;
        double fullWh = summary.TotalFullChargedCapacityMwh / 1000.0;
        double designWh = summary.TotalDesignCapacityMwh / 1000.0;

        if (summary.NewBatteryRuntimeGainPercent >= 1.0)
        {
            assessment.Summary += $" Nowa bateria ({designWh:0.0} Wh zamiast {fullWh:0.0} Wh) działałaby o ok. {summary.NewBatteryRuntimeGainPercent:0.#}% dłużej niż teraz.";
        }

        double currentWatts = _smoothedDischargeWatts > 0.8
            ? _smoothedDischargeWatts
            : (report.EstimatedActiveRuntimeFull.HasValue && report.EstimatedActiveRuntimeFull.Value.TotalHours > 0.5
                ? fullWh / report.EstimatedActiveRuntimeFull.Value.TotalHours
                : 12.0);

        double lightWatts = Math.Clamp(currentWatts * 0.58, 4.5, 9.0);
        double officeWatts = Math.Clamp(currentWatts * 0.90, 8.0, 15.0);
        double heavyWatts = Math.Clamp(currentWatts * 2.15, 22.0, 48.0);
        double videoWatts = Math.Clamp(currentWatts * 0.72, 6.5, 13.0);

        assessment.RuntimeEstimates.Add(BuildEstimate(
            "Oszczędzanie / Lekka praca",
            "Niska jasność ekranu, edycja dokumentów, Wi-Fi",
            remWh, fullWh, designWh, lightWatts));

        assessment.RuntimeEstimates.Add(BuildEstimate(
            "Wideo / Multimedia",
            "Odtwarzanie filmów lokalnie lub streaming HD",
            remWh, fullWh, designWh, videoWatts));

        assessment.RuntimeEstimates.Add(BuildEstimate(
            "Praca biurowa / Przeglądarka",
            "Wiele kart, komunikatory, średnia jasność",
            remWh, fullWh, designWh, officeWatts));

        assessment.RuntimeEstimates.Add(BuildEstimate(
            "Bieżące obciążenie (estymacja)",
            _smoothedDischargeWatts > 0.8
                ? "Obliczone na podstawie uśrednionego poboru mocy na żywo"
                : "Obliczone na podstawie danych historycznych / modelu",
            remWh, fullWh, designWh, currentWatts));

        assessment.RuntimeEstimates.Add(BuildEstimate(
            "Wysokie obciążenie / Gry",
            "CPU/GPU pod dużym obciążeniem, pełna jasność",
            remWh, fullWh, designWh, heavyWatts));

        // 3. Time to Full Charge
        if (summary.IsOnAcPower && summary.TotalRateMw > 500 && summary.TotalFullChargedCapacityMwh > summary.TotalRemainingCapacityMwh)
        {
            double missingWh = (summary.TotalFullChargedCapacityMwh - summary.TotalRemainingCapacityMwh) / 1000.0;
            double chargeW = Math.Max(rawWatts, _smoothedChargeWatts > 0 ? _smoothedChargeWatts : rawWatts);
            if (chargeW > 0.5)
            {
                // Apply slight tapering factor near 100% (CC/CV lithium charging)
                double chargePct = summary.OverallChargePercent;
                double taperFactor = chargePct > 80 ? 1.38 : 1.12;
                assessment.TimeToFullCharge = TimeSpan.FromHours(missingWh / chargeW * taperFactor);
            }
        }

        // 4. Degradation Trend
        assessment.Degradation = ComputeDegradationForecast(summary, report);

        // 5. Diagnostic Tips
        BuildDiagnosticTips(assessment, summary, health, wear);

        return assessment;
    }

    private static RuntimeEstimate BuildEstimate(string scenario, string description, double remWh, double fullWh, double designWh, double watts)
    {
        return new RuntimeEstimate
        {
            Scenario = scenario,
            Description = description,
            PowerWatts = watts,
            EstimatedRemaining = watts > 0.1 ? TimeSpan.FromHours(remWh / watts) : TimeSpan.Zero,
            EstimatedFromFull = watts > 0.1 ? TimeSpan.FromHours(fullWh / watts) : TimeSpan.Zero,
            EstimatedFromDesign = watts > 0.1 ? TimeSpan.FromHours(designWh / watts) : TimeSpan.Zero
        };
    }

    private static DegradationForecast ComputeDegradationForecast(SystemPowerSummary summary, BatteryReportData report)
    {
        var forecast = new DegradationForecast();
        var history = report.CapacityHistory.OrderBy(h => h.Date).ToList();

        if (history.Count < 2)
            return forecast;

        var first = history.First();
        var last = history.Last();
        double months = (last.Date - first.Date).TotalDays / 30.4375;

        if (months < 0.8 || summary.TotalDesignCapacityMwh == 0)
            return forecast;

        // Simple linear regression slope (mWh per day)
        double x0 = first.Date.ToOADate();
        double sumX = 0, sumY = 0, sumXY = 0, sumXX = 0;
        foreach (var pt in history)
        {
            double x = pt.Date.ToOADate() - x0;
            double y = pt.FullChargeCapacityMwh;
            sumX += x;
            sumY += y;
            sumXY += x * y;
            sumXX += x * x;
        }

        int n = history.Count;
        double denom = n * sumXX - sumX * sumX;
        if (Math.Abs(denom) < 1e-6)
            return forecast;

        double slopePerDay = (n * sumXY - sumX * sumY) / denom;
        double lossPerMonth = -slopePerDay * 30.4375;

        if (lossPerMonth <= 15)
        {
            forecast.MonthlyLossMwh = Math.Max(0, lossPerMonth);
            forecast.YearlyWearPercent = Math.Max(0, lossPerMonth * 12.0 / summary.TotalDesignCapacityMwh * 100.0);
            forecast.Summary = "Spadek pojemności jest bardzo powolny i stabilny. Bateria starzeje się wolniej niż średnia.";
            return forecast;
        }

        double yearlyWear = lossPerMonth * 12.0 / summary.TotalDesignCapacityMwh * 100.0;
        forecast.MonthlyLossMwh = lossPerMonth;
        forecast.YearlyWearPercent = yearlyWear;

        double thresholdMwh = summary.TotalDesignCapacityMwh * 0.80;
        if (summary.TotalFullChargedCapacityMwh <= thresholdMwh)
        {
            forecast.MonthsTo80Percent = 0;
            forecast.Summary = $"Bateria osiągnęła już próg 80% pojemności (obecne tempo spadku: ~{yearlyWear:0.0}% / rok).";
        }
        else
        {
            double remainingTo80 = summary.TotalFullChargedCapacityMwh - thresholdMwh;
            double monthsTo80 = remainingTo80 / lossPerMonth;
            forecast.MonthsTo80Percent = monthsTo80;
            forecast.ProjectedDateAt80Percent = DateTime.Today.AddDays(monthsTo80 * 30.4375);
            forecast.Summary =
                $"Średni spadek pojemności wynosi ~{lossPerMonth:0} mWh/miesiąc ({yearlyWear:0.0}%/rok). " +
                $"Próg 80% zdrowia zostanie osiągnięty orientacyjnie za {monthsTo80:0} mies. ({forecast.ProjectedDateAt80Percent:MM.yyyy}).";
        }

        return forecast;
    }

    private static void BuildDiagnosticTips(HealthAssessment assessment, SystemPowerSummary summary, double health, double wear)
    {
        if (health >= 85)
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Ok",
                Title = "Bardzo dobra kondycja ogniw",
                Description = $"Zachowano {health:0.0}% projektowej pojemności. Utrzymuj poziom naładowania w zakresie 20–80%, aby jak najdłużej zachować ten stan."
            });
        }
        else if (health >= 70)
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Warning",
                Title = $"Umiarkowane zużycie ({wear:0.0}%)",
                Description = "Pojemność baterii spadła poniżej 85%. Jeśli producent oferuje limit ładowania (np. do 80%), warto go włączyć podczas pracy stacjonarnej."
            });
        }
        else
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Critical",
                Title = $"Wysokie zużycie ({wear:0.0}%)",
                Description = "Bateria jest mocno wyeksploatowana. Rozważ wymianę ogniwa, szczególnie jeśli obserwujesz nagłe wyłączenia lub bardzo krótki czas pracy."
            });
        }

        if (summary.MaxCycleCount >= 500)
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Warning",
                Title = $"Wysoka liczba cykli ładowania ({summary.MaxCycleCount})",
                Description = "Typowa bateria litowo-jonowa w laptopie jest projektowana na 300–500 pełnych cykli do ~80% pojemności."
            });
        }
        else if (summary.MaxCycleCount > 0)
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Info",
                Title = $"Liczba cykli: {summary.MaxCycleCount}",
                Description = "Liczba cykli ładowania mieści się w normalnym zakresie eksploatacyjnym."
            });
        }

        if (summary.MaxTemperatureC.HasValue)
        {
            if (summary.MaxTemperatureC >= 45)
            {
                assessment.Tips.Add(new DiagnosticTip
                {
                    Severity = "Critical",
                    Title = $"Wysoka temperatura baterii ({summary.MaxTemperatureC:0.0} °C)",
                    Description = "Wysoka temperatura znacząco przyspiesza degradację chemiczną ogniw Li-Ion. Zapewnij lepszą wentylację i unikaj pełnego obciążenia podczas ładowania."
                });
            }
            else if (summary.MaxTemperatureC >= 38)
            {
                assessment.Tips.Add(new DiagnosticTip
                {
                    Severity = "Warning",
                    Title = $"Podwyższona temperatura ({summary.MaxTemperatureC:0.0} °C)",
                    Description = "Staraj się unikać trzymania laptopa na miękkich powierzchniach (łóżko, koc), które blokują wloty powietrza."
                });
            }
            else
            {
                assessment.Tips.Add(new DiagnosticTip
                {
                    Severity = "Ok",
                    Title = $"Optymalna temperatura ({summary.MaxTemperatureC:0.0} °C)",
                    Description = "Temperatura baterii mieści się w bezpiecznym, zalecanym zakresie."
                });
            }
        }

        if (summary.ActivePowerSchemeName.Contains("Wysoka", StringComparison.OrdinalIgnoreCase) && !summary.IsOnAcPower)
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Warning",
                Title = "Plan 'Wysoka wydajność' podczas pracy na baterii",
                Description = "Ten plan utrzymuje wyższe taktowanie procesora i zwiększa pobór mocy. Przełącz na 'Zrównoważony' lub 'Oszczędzanie energii', aby wydłużyć czas pracy."
            });
        }

        if (summary.OverallChargePercent > 95 && summary.IsOnAcPower)
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Info",
                Title = "Stałe ładowanie do 100%",
                Description = "Jeśli urządzenie pracuje głównie na zasilaczu AC, ustawienie limitu ładowania na 80% w aplikacji producenta (Lenovo Vantage, Dell Power Manager, MyASUS itp.) wydłuża żywotność baterii."
            });
        }

        if (!summary.IsOnAcPower && Math.Abs(summary.TotalRateMw) > 22000)
        {
            assessment.Tips.Add(new DiagnosticTip
            {
                Severity = "Warning",
                Title = $"Wysoki pobór mocy ({Math.Abs(summary.TotalRateMw) / 1000.0:0.0} W)",
                Description = "Aktualny pobór mocy jest wysoki. Obniżenie jasności ekranu lub zamknięcie zasobożernych aplikacji znacząco wydłuży czas działania."
            });
        }
    }
}
