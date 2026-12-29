namespace Vire.Core;

/// <summary>The result of estimating time until the battery runs out. The default value carries no result.</summary>
public union RuntimeEstimate(AvailableEstimate, PendingEstimate, UnavailableEstimate);

/// <summary>The result of estimating time until full charge. The default value carries no result.</summary>
public union ChargeEstimate(AvailableEstimate, PendingEstimate, UnavailableEstimate);

/// <summary>Identifies the reading or observation used to calculate an estimate.</summary>
public enum EstimateSource
{
    Windows,
    ReportedDischargeRate,
    ObservedConsumption,
    ReportedChargeRate,
    ObservedCharging
}

/// <summary>A usable time estimate and the source it was derived from.</summary>
public sealed record AvailableEstimate
{
    /// <summary>Upper bound used to reject unknown native values and durations inflated by near-zero rates.</summary>
    public static readonly TimeSpan MaximumDuration = TimeSpan.FromDays(7);

    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is outside the usable range.</exception>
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

    /// <summary>Checks whether the duration is positive and at most <see cref="MaximumDuration"/>.</summary>
    public static bool IsValid(TimeSpan duration) => duration > TimeSpan.Zero && duration <= MaximumDuration;
}

/// <summary>The estimator is still collecting enough observations to infer a rate.</summary>
public sealed record PendingEstimate;

/// <summary>The current power state or readings do not support an estimate.</summary>
public sealed record UnavailableEstimate;
