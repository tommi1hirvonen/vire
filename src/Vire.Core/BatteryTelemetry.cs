namespace Vire.Core;

/// <summary>Classifies the battery and its relationship to external power.</summary>
public closed class PowerState
{
    private PowerState() { }

    public sealed class Discharging : PowerState;
    public sealed class Charging : PowerState;
    /// <summary>External power is connected and the battery is idle, possibly below full charge.</summary>
    public sealed class Connected : PowerState;
    /// <summary>The system confirms that no battery is present.</summary>
    public sealed class NoBattery : PowerState;
    /// <summary>The battery state could not be determined. Individual readings may still be known.</summary>
    public sealed class Unavailable : PowerState;
}

/// <summary>A whole-number charge level from 0 to 100, inclusive.</summary>
public readonly record struct BatteryPercentage
{
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is outside 0–100.</exception>
    public BatteryPercentage(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);
        Value = value;
    }

    public int Value { get; }
}

/// <summary>A non-negative quantity of battery energy in milliwatt-hours.</summary>
public readonly record struct BatteryEnergy
{
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="milliwattHours"/> is negative.</exception>
    public BatteryEnergy(int milliwattHours)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliwattHours);
        MilliwattHours = milliwattHours;
    }

    public int MilliwattHours { get; }
}

/// <summary>Power drawn from the battery, expressed as a positive magnitude in milliwatts.</summary>
public readonly record struct DischargeRate
{
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="milliwatts"/> is non-finite or non-positive.</exception>
    public DischargeRate(double milliwatts)
    {
        if (!double.IsFinite(milliwatts) || milliwatts <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliwatts));
        }

        Milliwatts = milliwatts;
    }

    public double Milliwatts { get; }
    /// <summary>Indicates whether this instance represents a usable rate. The default instance is invalid.</summary>
    public bool IsValid => Milliwatts > 0;
}

/// <summary>Power going into the battery, expressed as a positive magnitude in milliwatts.</summary>
public readonly record struct ChargeRate
{
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="milliwatts"/> is non-finite or non-positive.</exception>
    public ChargeRate(double milliwatts)
    {
        if (!double.IsFinite(milliwatts) || milliwatts <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliwatts));
        }

        Milliwatts = milliwatts;
    }

    public double Milliwatts { get; }
    /// <summary>Indicates whether this instance represents a usable rate. The default instance is invalid.</summary>
    public bool IsValid => Milliwatts > 0;
}

/// <summary>A battery snapshot. Missing readings are independently unknown.</summary>
/// <param name="State">The classified power state.</param>
/// <param name="Percentage">The reported charge level.</param>
/// <param name="WindowsRuntime">The operating system's remaining discharge estimate.</param>
/// <param name="RemainingEnergy">The reported energy currently stored in the battery.</param>
/// <param name="ReportedDischarge">The discharge rate reported by the system.</param>
/// <param name="DesignEnergy">The reported maximum capacity used to detect changes between discharge samples.</param>
/// <param name="NeedsRecheck">Whether conflicting readings warrant a prompt retry.</param>
public sealed record BatteryTelemetry(
    PowerState State,
    BatteryPercentage? Percentage = null,
    TimeSpan? WindowsRuntime = null,
    BatteryEnergy? RemainingEnergy = null,
    DischargeRate? ReportedDischarge = null,
    BatteryEnergy? DesignEnergy = null,
    bool NeedsRecheck = false)
{
    /// <summary>Whether external power is connected, when known independently of the battery state.</summary>
    public bool? ExternalPower { get; init; }
    /// <summary>The current full-charge capacity reported by the battery gauge, used as the charging target.</summary>
    public BatteryEnergy? FullChargeEnergy { get; init; }
    /// <summary>The charging rate reported by the battery gauge.</summary>
    public ChargeRate? ReportedCharge { get; init; }
}
