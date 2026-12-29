using Vire.Core;

namespace Vire;

/// <summary>Formats the battery summary shown in the notification area.</summary>
internal static class BatteryTooltip
{
    /// <summary>Shows discharge runtime or time to full when applicable, even if the charge level is unknown.</summary>
    internal static string Format(BatteryTelemetry telemetry, RuntimeEstimate estimate,
        ChargeEstimate chargeEstimate = default)
    {
        var status = telemetry.State switch
        {
            PowerState.Discharging => "Discharging",
            PowerState.Charging => "Charging",
            PowerState.Connected => "Connected to power",
            PowerState.NoBattery => "No battery detected",
            PowerState.Unavailable => "Battery information unavailable"
        };

        var text = telemetry is { Percentage: { } percentage, State: not PowerState.NoBattery }
            ? $"Vire\n{percentage.Value}%\n{status}"
            : $"Vire\n{status}";

        return telemetry switch
        {
            { State: PowerState.Discharging } => $"{text}\n{FormatEstimate(estimate)}",
            { State: PowerState.Charging, Percentage: not { Value: 100 } } =>
                $"{text}\n{FormatChargeEstimate(chargeEstimate)}",
            _ => text
        };
    }

    private static string FormatChargeEstimate(ChargeEstimate estimate) => estimate switch
    {
        AvailableEstimate available => $"Estimated until full: {FormatDuration(available.Duration)}",
        PendingEstimate => "Estimating time to full…",
        UnavailableEstimate or null => "Time to full unavailable"
    };

    private static string FormatEstimate(RuntimeEstimate estimate) => estimate switch
    {
        AvailableEstimate available => $"Estimated remaining: {FormatDuration(available.Duration)}",
        PendingEstimate => "Estimating…",
        UnavailableEstimate or null => "Estimate unavailable"
    };

    private static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.FromMinutes(1))
        {
            return "under 1 min";
        }

        var minutes = (int)Math.Round(duration.TotalMinutes, MidpointRounding.AwayFromZero);
        return minutes >= 60 ? $"{minutes / 60} h {minutes % 60:00} min" : $"{minutes} min";
    }
}
