namespace Vire.Core;

/// <summary>Maintains discharge history across readings to estimate remaining battery runtime.</summary>
/// <param name="clock">Provides monotonic timestamps for sampling and smoothing.</param>
public sealed class RuntimeEstimator(TimeProvider clock)
{
    /// <summary>Normal polling interval while discharging, also used to determine when history is stale.</summary>
    public static readonly TimeSpan DischargeRefreshInterval = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan StaleGap = DischargeRefreshInterval * 3;
    private static readonly TimeSpan RateTimeConstant = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ObservationWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MinimumObservation = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MinimumSampleSpacing = TimeSpan.FromSeconds(5);
    private static readonly UnavailableEstimate Unavailable = new();
    private static readonly PendingEstimate Pending = new();

    private long? _lastTimestamp;
    private double? _smoothedRate;
    private long? _observationStart;
    private BatteryEnergy? _lastDesignEnergy;
    private readonly Queue<CapacitySample> _capacity = new();
    private CapacitySample? _lastCapacitySample;

    /// <summary>Processes the next reading, preferring Windows runtime, then reported rate, then observed loss.</summary>
    public RuntimeEstimate Update(BatteryTelemetry telemetry)
    {
        if (telemetry.State is not PowerState.Discharging)
        {
            Reset();
            return Unavailable;
        }

        var timestamp = clock.GetTimestamp();
        var elapsed = _lastTimestamp is { } previous ? clock.GetElapsedTime(previous, timestamp) : TimeSpan.Zero;
        if (elapsed < TimeSpan.Zero || elapsed > StaleGap)
        {
            Reset();
        }

        _lastTimestamp = timestamp;
        // Keep the fallback ready in case Windows or the reported rate disappears on the next read.
        var observed = ObserveCapacity(telemetry, timestamp);

        if (telemetry.WindowsRuntime is { } native && AvailableEstimate.IsValid(native))
        {
            _smoothedRate = null;
            return new AvailableEstimate(native, EstimateSource.Windows);
        }

        if (telemetry is { RemainingEnergy.MilliwattHours: > 0, ReportedDischarge: { IsValid: true } rate })
        {
            // Weight by elapsed time so bursts of power events do not speed up smoothing.
            var weight = 1 - Math.Exp(-elapsed.TotalSeconds / RateTimeConstant.TotalSeconds);
            _smoothedRate = _smoothedRate is { } previousRate
                ? previousRate + weight * (rate.Milliwatts - previousRate)
                : rate.Milliwatts;

            if (EstimateFromRate(telemetry.RemainingEnergy, _smoothedRate.Value, EstimateSource.ReportedDischargeRate)
                is { } reported)
            {
                return reported;
            }
        }
        else
        {
            _smoothedRate = null;
        }

        return observed;
    }

    /// <summary>Clears rate smoothing and capacity history before a new discharge session.</summary>
    public void Reset()
    {
        _lastTimestamp = null;
        _smoothedRate = null;
        ClearCapacityHistory();
    }

    private void ClearCapacityHistory()
    {
        _observationStart = null;
        _lastDesignEnergy = null;
        _lastCapacitySample = null;
        _capacity.Clear();
    }

    private RuntimeEstimate ObserveCapacity(BatteryTelemetry telemetry, long timestamp)
    {
        if (telemetry.RemainingEnergy is not { MilliwattHours: > 0 } remaining)
        {
            ClearCapacityHistory();
            return Unavailable;
        }

        // A gauge jump or capacity change invalidates the loss calculation. Live rate smoothing can continue.
        if ((_lastDesignEnergy is { } design && telemetry.DesignEnergy is { } newDesign && design != newDesign) ||
            (_lastCapacitySample is { } previous && IsCapacityDiscontinuity(previous, remaining, timestamp)))
        {
            ClearCapacityHistory();
        }

        _observationStart ??= timestamp;
        _lastDesignEnergy = telemetry.DesignEnergy ?? _lastDesignEnergy;

        while (_capacity.TryPeek(out var old) && clock.GetElapsedTime(old.Timestamp, timestamp) > ObservationWindow)
        {
            _capacity.Dequeue();
        }

        if (_lastCapacitySample is not { } last || clock.GetElapsedTime(last.Timestamp, timestamp) >= MinimumSampleSpacing)
        {
            var sample = new CapacitySample(timestamp, remaining.MilliwattHours);
            _capacity.Enqueue(sample);
            _lastCapacitySample = sample;
        }

        var first = _capacity.Peek();
        var span = clock.GetElapsedTime(first.Timestamp, timestamp);
        var consumed = first.MilliwattHours - remaining.MilliwattHours;
        // Require measurable loss over a meaningful interval to avoid extrapolating from gauge noise.
        const int minimumLossMilliwattHours = 20;
        if (span >= MinimumObservation && consumed >= minimumLossMilliwattHours &&
            EstimateFromRate(remaining, consumed / span.TotalHours, EstimateSource.ObservedConsumption) is { } estimate)
        {
            return estimate;
        }

        if (clock.GetElapsedTime(_observationStart.Value, timestamp) < ObservationWindow)
        {
            return Pending;
        }

        return Unavailable;
    }

    private bool IsCapacityDiscontinuity(CapacitySample previous, BatteryEnergy remaining, long timestamp)
    {
        var change = remaining.MilliwattHours - previous.MilliwattHours;
        var allowableIncrease = Math.Max(50, previous.MilliwattHours * 0.005);
        var elapsed = clock.GetElapsedTime(previous.Timestamp, timestamp);
        // Allow coarse capacity steps and unusually heavy notebook loads.
        var allowableLoss = Math.Max(500, 300_000 * elapsed.TotalHours);
        return change > allowableIncrease || -change > allowableLoss;
    }

    private static AvailableEstimate? EstimateFromRate(BatteryEnergy? energy, double rate, EstimateSource source)
    {
        if (energy is not { MilliwattHours: > 0 } remaining || !double.IsFinite(rate) || rate <= 0)
        {
            return null;
        }

        var hours = remaining.MilliwattHours / rate;
        if (hours > AvailableEstimate.MaximumDuration.TotalHours)
        {
            return null;
        }

        var duration = TimeSpan.FromHours(hours);
        return AvailableEstimate.IsValid(duration) ? new AvailableEstimate(duration, source) : null;
    }

    private readonly record struct CapacitySample(long Timestamp, int MilliwattHours);
}
