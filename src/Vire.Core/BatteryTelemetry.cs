namespace Vire.Core;

public closed class PowerState
{
    private PowerState() { }

    public sealed class Discharging : PowerState;
    public sealed class Charging : PowerState;
    public sealed class Connected : PowerState;
    public sealed class NoBattery : PowerState;
    public sealed class Unavailable : PowerState;
}

public readonly record struct BatteryPercentage
{
    public BatteryPercentage(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);
        Value = value;
    }

    public int Value { get; }
}

public readonly record struct BatteryEnergy
{
    public BatteryEnergy(int milliwattHours)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliwattHours);
        MilliwattHours = milliwattHours;
    }

    public int MilliwattHours { get; }
}

public readonly record struct DischargeRate
{
    public DischargeRate(double milliwatts)
    {
        if (!double.IsFinite(milliwatts) || milliwatts <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliwatts));
        }

        Milliwatts = milliwatts;
    }

    public double Milliwatts { get; }
    public bool IsValid => Milliwatts > 0;
}

public readonly record struct ChargeRate
{
    public ChargeRate(double milliwatts)
    {
        if (!double.IsFinite(milliwatts) || milliwatts <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliwatts));
        }

        Milliwatts = milliwatts;
    }

    public double Milliwatts { get; }
    public bool IsValid => Milliwatts > 0;
}

public sealed record BatteryTelemetry(
    PowerState State,
    BatteryPercentage? Percentage = null,
    TimeSpan? WindowsRuntime = null,
    BatteryEnergy? RemainingEnergy = null,
    DischargeRate? ReportedDischarge = null,
    BatteryEnergy? DesignEnergy = null,
    bool NeedsRecheck = false)
{
    public bool? ExternalPower { get; init; }
    public BatteryEnergy? FullChargeEnergy { get; init; }
    public ChargeRate? ReportedCharge { get; init; }
}
