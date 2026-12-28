using System.Diagnostics;
using Vire.Core;

namespace Vire;

// State transitions run on the UI thread. The scheduler and telemetry worker post back to it.
internal sealed class BatteryMonitor : IDisposable
{
    private static readonly TimeSpan EventDelay = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan IdleInterval = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(10);
    private static readonly BatteryTelemetry Unavailable = new(new PowerState.Unavailable());

    private readonly TimeProvider _clock;
    private readonly SynchronizationContext _ui;
    private readonly Func<Task<BatteryTelemetry>> _read;
    private readonly Action<TrayPresentation> _show;
    private readonly RuntimeEstimator _estimator;
    private readonly ITimer _timer;
    private (long Start, TimeSpan Delay, bool ReadDeadline)? _due;
    private long _readStarted;
    private int _readGeneration;
    private TrayPresentation? _lastPresentation;
    private bool _reading;
    private bool _eventPending;
    private bool _retriedConflict;
    private bool _suspended;
    private bool _waitingForUser;
    private volatile bool _disposed;
    private int _generation;

    internal BatteryMonitor(TimeProvider clock, SynchronizationContext ui,
        Func<Task<BatteryTelemetry>> read, Action<TrayPresentation> show)
    {
        _clock = clock;
        _ui = ui;
        _read = read;
        _show = show;
        _estimator = new RuntimeEstimator(clock);
        _timer = clock.CreateTimer(_ => Post(Tick), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    internal void Start()
    {
        Show(Unavailable, default);
        Schedule(TimeSpan.Zero);
    }

    internal void PowerChanged(bool sourceChanged)
    {
        if (_suspended || _waitingForUser)
        {
            return;
        }

        if (sourceChanged && (!_reading || _readGeneration == _generation))
        {
            Invalidate();
        }

        _retriedConflict = false;
        if (!_eventPending)
        {
            _eventPending = true;
            Schedule(EventDelay);
        }
    }

    internal void Suspend()
    {
        _suspended = true;
        _waitingForUser = false;
        _eventPending = false;
        Invalidate();
        _due = null;
        _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    internal void Resume(bool unattended)
    {
        _suspended = false;
        _waitingForUser = unattended;
        _eventPending = false;
        _retriedConflict = false;
        Invalidate();
        Schedule(unattended ? IdleInterval : TimeSpan.Zero);
    }

    internal void DisplayOn()
    {
        if (_waitingForUser)
        {
            Resume(unattended: false);
        }
    }

    private void Invalidate()
    {
        _generation++;
        _estimator.Reset();
        Show(Unavailable, default);
    }

    private void Schedule(TimeSpan delay, bool readDeadline = false)
    {
        _due = (_clock.GetTimestamp(), delay, readDeadline);
        _timer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void Tick()
    {
        if (_suspended || _due is not { } due)
        {
            return;
        }

        var remaining = due.Delay - _clock.GetElapsedTime(due.Start);
        if (remaining > TimeSpan.Zero)
        {
            _timer.Change(remaining, Timeout.InfiniteTimeSpan);
            return;
        }

        _due = null;
        if (_reading)
        {
            _eventPending |= !due.ReadDeadline;
            var readTimeLeft = ReadTimeout - _clock.GetElapsedTime(_readStarted);
            if (readTimeLeft > TimeSpan.Zero)
            {
                Schedule(readTimeLeft, readDeadline: true);
            }
            else if (_readGeneration == _generation)
            {
                Invalidate();
            }

            return;
        }

        _reading = true;
        _readStarted = _clock.GetTimestamp();
        _readGeneration = _generation;
        _eventPending = false;
        _waitingForUser = false;
        Schedule(ReadTimeout, readDeadline: true);
        _ = ReadAsync();
    }

    private async Task ReadAsync()
    {
        BatteryTelemetry telemetry;
        try
        {
            telemetry = await _read().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            telemetry = Unavailable;
        }

        Post(() => Complete(telemetry));
    }

    private void Complete(BatteryTelemetry telemetry)
    {
        var generation = _readGeneration;
        _reading = false;
        if (_suspended)
        {
            return;
        }

        if (generation == _generation)
        {
            if (_clock.GetElapsedTime(_readStarted) < ReadTimeout)
            {
                Show(telemetry, _estimator.Update(telemetry));
            }
            else
            {
                Invalidate();
            }
        }

        if (_due is { ReadDeadline: false })
        {
            return;
        }

        if (_eventPending || generation != _generation)
        {
            Schedule(_waitingForUser ? IdleInterval : EventDelay);
        }
        else if (telemetry.NeedsRecheck && !_retriedConflict)
        {
            _retriedConflict = true;
            Schedule(EventDelay);
        }
        else
        {
            _retriedConflict = telemetry.NeedsRecheck;
            Schedule(telemetry.State is PowerState.Discharging ? RuntimeEstimator.DischargeRefreshInterval : IdleInterval);
        }
    }

    private void Show(BatteryTelemetry telemetry, RuntimeEstimate estimate)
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
        var presentation = new TrayPresentation(BatteryTooltip.Format(telemetry, estimate), icon);
        if (presentation != _lastPresentation)
        {
            _lastPresentation = presentation;
            _show(presentation);
        }
    }

    private void Post(Action action)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _ui.Post(_ =>
            {
                if (!_disposed)
                {
                    action();
                }
            }, null);
        }
        catch (InvalidOperationException) when (_disposed)
        {
            // The UI can exit while a telemetry read is in flight.
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
    }
}
