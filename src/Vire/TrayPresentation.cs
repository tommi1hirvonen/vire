using Vire.Core;

namespace Vire;

/// <summary>Battery states represented by the tray icons, independent of the taskbar color mode.</summary>
internal enum TrayIconVariant
{
    Neutral,
    Charging,
    Full,
    Connected,
    Discharging
}

/// <summary>The tooltip and icon state derived from the same battery snapshot.</summary>
internal readonly record struct TrayPresentation(string Text, TrayIconVariant Icon)
{
    /// <summary>Maps battery state to an icon, using confirmed external power when battery details are unavailable.</summary>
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
