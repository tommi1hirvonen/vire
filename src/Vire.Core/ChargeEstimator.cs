namespace Vire.Core;

/// <summary>Estimates time to full charge from a reported or observed rate, accounting for taper near full.</summary>
/// <param name="clock">Provides monotonic timestamps for sampling and smoothing.</param>
public sealed class ChargeEstimator(TimeProvider clock)
{
    // Model a constant bulk rate followed by a linear drop from 80% charge to full.
    private const double TaperStart = 0.8;
    private const double FullRateFactor = 0.2;
    private const double TaperSlope = (1 - FullRateFactor) / (1 - TaperStart);
    private const int MinimumGain = 20;
    private static readonly TimeSpan ObservationWindow = TimeSpan.FromMinutes(6);
    private static readonly TimeSpan MinimumObservation = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MinimumSampleSpacing = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RateTimeConstant = TimeSpan.FromMinutes(2);
    private static readonly UnavailableEstimate Unavailable = new();
    private static readonly PendingEstimate Pending = new();

    private readonly Queue<CapacitySample> _samples = new();
    private CapacitySample? _lastReading;
    private int _fullCapacity;
    private long _observationStart;
    private long _lastSampleTimestamp;
    private double? _smoothedBulkRate;

    /// <summary>Processes the next reading, using observed energy gain when a live charge rate is missing or unusable.</summary>
    public ChargeEstimate Update(BatteryTelemetry telemetry)
    {
        if (telemetry is not
            {
                State: PowerState.Charging,
                ExternalPower: not false,
                Percentage: not { Value: 100 },
                RemainingEnergy.MilliwattHours: var remaining,
                FullChargeEnergy.MilliwattHours: var full
            } || remaining >= full)
        {
            Reset();
            return Unavailable;
        }

        var timestamp = clock.GetTimestamp();
        var elapsed = _lastReading is { } last ? clock.GetElapsedTime(last.Timestamp, timestamp) : TimeSpan.Zero;
        // Changes to the target or jumps in gauge readings make earlier samples incomparable.
        if (_fullCapacity != full || elapsed < TimeSpan.Zero || elapsed > ObservationWindow ||
            (_lastReading is { } previous && IsCapacityDiscontinuity(previous, remaining, full, elapsed)))
        {
            Reset();
        }

        if (_lastReading is null)
        {
            _observationStart = timestamp;
            _fullCapacity = full;
        }

        var current = new CapacitySample(timestamp, remaining);
        _lastReading = current;
        while (_samples.TryPeek(out var old) && clock.GetElapsedTime(old.Timestamp, timestamp) > ObservationWindow)
        {
            _samples.Dequeue();
        }

        if (_samples.Count == 0 || clock.GetElapsedTime(_lastSampleTimestamp, timestamp) >= MinimumSampleSpacing)
        {
            _samples.Enqueue(current);
            _lastSampleTimestamp = timestamp;
        }

        var first = _samples.Peek();
        var span = clock.GetElapsedTime(first.Timestamp, timestamp);
        var gain = remaining - first.Remaining;
        if (telemetry.ReportedCharge is { IsValid: true } rate)
        {
            var rateFactor = RateFactor((double)remaining / full);
            // Smooth on the same basis as the curve so the expected taper does not lag behind.
            var bulkRate = rate.Milliwatts / rateFactor;
            var weight = 1 - Math.Exp(-elapsed.TotalSeconds / RateTimeConstant.TotalSeconds);
            _smoothedBulkRate = _smoothedBulkRate is { } previousRate
                ? previousRate + weight * (bulkRate - previousRate)
                : bulkRate;

            // A gauge may update in coarse steps. Only reject a stalled reading when even
            // a whole percentage point of gain should have been visible at the reported rate.
            if (span >= MinimumObservation && gain < MinimumGain && rate.Milliwatts * span.TotalHours >= full * 0.01)
            {
                _smoothedBulkRate = null;
                return Unavailable;
            }

            if (EstimateFromRate(remaining, full, _smoothedBulkRate.Value * rateFactor, EstimateSource.ReportedChargeRate)
                is { } reported)
            {
                return reported;
            }
        }
        else
        {
            _smoothedBulkRate = null;
        }

        if (span >= MinimumObservation && gain >= MinimumGain &&
            EstimateFromRate(remaining, full, gain / span.TotalHours, EstimateSource.ObservedCharging) is { } observed)
        {
            return observed;
        }

        if (span < MinimumObservation || (gain < MinimumGain && clock.GetElapsedTime(_observationStart, timestamp) < ObservationWindow))
        {
            return Pending;
        }

        return Unavailable;
    }

    /// <summary>Clears rate smoothing and energy observations before a new charging session.</summary>
    public void Reset()
    {
        _lastReading = null;
        _fullCapacity = 0;
        _smoothedBulkRate = null;
        _samples.Clear();
    }

    private static bool IsCapacityDiscontinuity(CapacitySample previous, int remaining, int full, TimeSpan elapsed)
    {
        var gain = remaining - previous.Remaining;
        // Allow coarse gauge steps and fast charging while rejecting implausible jumps.
        var allowableLoss = Math.Max(50, full * 0.005);
        var allowableGain = Math.Max(500, 300_000 * elapsed.TotalHours);
        return -gain > allowableLoss || gain > allowableGain;
    }

    private static double RateFactor(double chargeFraction) =>
        Math.Min(1, FullRateFactor + TaperSlope * (1 - chargeFraction));

    private static AvailableEstimate? EstimateFromRate(int remaining, int full, double rate, EstimateSource source)
    {
        var chargeFraction = (double)remaining / full;
        var currentRateFactor = RateFactor(chargeFraction);
        var bulkFraction = Math.Max(0, TaperStart - chargeFraction);
        // Integrate the reciprocal of the linear rate factor over the remaining taper.
        var taperFraction = Math.Log(currentRateFactor / FullRateFactor) / TaperSlope;
        var hours = (bulkFraction + taperFraction) * full * currentRateFactor / rate;
        if (!double.IsFinite(hours) || hours <= 0 || hours > AvailableEstimate.MaximumDuration.TotalHours)
        {
            return null;
        }

        var duration = TimeSpan.FromHours(hours);
        return AvailableEstimate.IsValid(duration) ? new AvailableEstimate(duration, source) : null;
    }

    private readonly record struct CapacitySample(long Timestamp, int Remaining);
}
