using Vire.Core;

namespace Vire;

internal static class BatteryTooltip
{
    internal static string Format(BatteryTelemetry telemetry, RuntimeEstimate estimate)
    {
        var status = telemetry.State switch
        {
            PowerState.Discharging => "Discharging",
            PowerState.Charging => "Charging",
            PowerState.Connected => "Connected to power",
            PowerState.NoBattery => "No battery detected",
            PowerState.Unavailable => "Battery information unavailable"
        };

        var text = telemetry.Percentage is { } percentage && telemetry.State is not PowerState.NoBattery
            ? $"Vire • {percentage.Value}% • {status}"
            : $"Vire • {status}";

        return telemetry.State is PowerState.Discharging
            ? $"{text} • {FormatEstimate(estimate)}"
            : text;
    }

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
