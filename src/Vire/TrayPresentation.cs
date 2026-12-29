using Vire.Core;

namespace Vire;

internal enum TrayIconVariant
{
    Neutral,
    Charging,
    Full,
    Connected,
    Discharging
}

internal readonly record struct TrayPresentation(string Text, TrayIconVariant Icon)
{
    internal static TrayPresentation FromTelemetry(BatteryTelemetry telemetry, RuntimeEstimate estimate,
        ChargeEstimate chargeEstimate)
    {
        var icon = telemetry.State switch
        {
            PowerState.Charging => TrayIconVariant.Charging,
            PowerState.Connected when telemetry.Percentage is { Value: 100 } => TrayIconVariant.Full,
            PowerState.Connected => TrayIconVariant.Connected,
            PowerState.Discharging => TrayIconVariant.Discharging,
            _ when telemetry.ExternalPower == true => TrayIconVariant.Connected,
            _ => TrayIconVariant.Neutral
        };
        return new TrayPresentation(BatteryTooltip.Format(telemetry, estimate, chargeEstimate), icon);
    }
}
