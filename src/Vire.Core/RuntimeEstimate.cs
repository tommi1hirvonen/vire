namespace Vire.Core;

public union RuntimeEstimate(AvailableEstimate, PendingEstimate, UnavailableEstimate);
public union ChargeEstimate(AvailableEstimate, PendingEstimate, UnavailableEstimate);

public enum EstimateSource
{
    Windows,
    ReportedDischargeRate,
    ObservedConsumption,
    ReportedChargeRate,
    ObservedCharging
}

public sealed record AvailableEstimate
{
    // Broad guard against unknown values and ratios inflated by near-zero rates.
    public static readonly TimeSpan MaximumDuration = TimeSpan.FromDays(7);

    public AvailableEstimate(TimeSpan duration, EstimateSource source)
    {
        if (!IsValid(duration))
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        Duration = duration;
        Source = source;
    }

    public TimeSpan Duration { get; }
    public EstimateSource Source { get; }

    public static bool IsValid(TimeSpan duration) => duration > TimeSpan.Zero && duration <= MaximumDuration;
}

public sealed record PendingEstimate;
public sealed record UnavailableEstimate;
