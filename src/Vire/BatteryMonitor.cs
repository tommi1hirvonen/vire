using System.Diagnostics;
using Vire.Core;

namespace Vire;

/// <summary>Schedules battery reads and publishes changes to the tray presentation.</summary>
/// <remarks>State transitions run on the UI thread. The scheduler and telemetry worker post back to it.</remarks>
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
    private readonly ChargeEstimator _chargeEstimator;
    private readonly ITimer _timer;
    private ScheduledTick? _due;
    private InFlightRead? _inFlight;
    private TrayPresentation? _lastPresentation;
    private bool _eventPending;
    private bool _retriedConflict;
    private MonitorMode _mode = MonitorMode.Active;
    private volatile bool _disposed;

    /// <param name="clock">Supplies the scheduler and timestamps for both estimators.</param>
    /// <param name="ui">The UI context that owns monitor state and receives presentation updates.</param>
    /// <param name="read">Starts an asynchronous telemetry read each time it is called.</param>
    /// <param name="show">Receives the initial presentation and subsequent changes on the UI thread.</param>
    internal BatteryMonitor(TimeProvider clock, SynchronizationContext ui,
        Func<Task<BatteryTelemetry>> read, Action<TrayPresentation> show)
    {
        _clock = clock;
        _ui = ui;
        _read = read;
        _show = show;
        _estimator = new RuntimeEstimator(clock);
        _chargeEstimator = new ChargeEstimator(clock);
        _timer = clock.CreateTimer(_ => Post(Tick), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Publishes the initial unavailable state and queues the first read.</summary>
    internal void Start()
    {
        Show(Unavailable, default);
        Schedule(TimeSpan.Zero);
    }

    /// <summary>Coalesces power notifications into a refresh. A source change also invalidates existing estimates.</summary>
    internal void PowerChanged(bool sourceChanged)
    {
        if (_mode != MonitorMode.Active)
        {
            return;
        }

        if (sourceChanged && _inFlight is not InFlightRead.Invalidated)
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

    /// <summary>Stops polling and discards any readings started before suspension.</summary>
    internal void Suspend()
    {
        _mode = MonitorMode.Suspended;
        _eventPending = false;
        Invalidate();
        _due = null;
        _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Clears stale readings and delays the first refresh after an unattended wake.</summary>
    internal void Resume(bool unattended)
    {
        _mode = unattended ? MonitorMode.WaitingForUser : MonitorMode.Active;
        _eventPending = false;
        _retriedConflict = false;
        Invalidate();
        Schedule(unattended ? IdleInterval : TimeSpan.Zero);
    }

    /// <summary>Expedites the deferred refresh when the display turns on after an unattended wake.</summary>
    internal void DisplayOn()
    {
        if (_mode == MonitorMode.WaitingForUser)
        {
            Resume(unattended: false);
        }
    }

    private void Invalidate()
    {
        if (_inFlight is InFlightRead.Current read)
        {
            // An invalidated read still occupies the worker until it completes.
            _inFlight = new InFlightRead.Invalidated(read.StartedAt);
        }

        _estimator.Reset();
        _chargeEstimator.Reset();
        Show(Unavailable, default);
    }

    private void Schedule(TimeSpan delay, TickPurpose purpose = TickPurpose.Refresh)
    {
        _due = new ScheduledTick(_clock.GetTimestamp(), delay, purpose);
        _timer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void Tick()
    {
        if (_mode == MonitorMode.Suspended || _due is not { } due)
        {
            return;
        }

        // A timer callback may have been queued before a newer refresh replaced its schedule.
        var remaining = due.Delay - _clock.GetElapsedTime(due.ScheduledAt);
        if (remaining > TimeSpan.Zero)
        {
            _timer.Change(remaining, Timeout.InfiniteTimeSpan);
            return;
        }

        _due = null;
        if (_inFlight is { } read)
        {
            // Preserve a refresh request while the single worker is busy and use the timer for its deadline.
            _eventPending |= due.Purpose == TickPurpose.Refresh;
            var readTimeLeft = ReadTimeout - _clock.GetElapsedTime(read.StartedAt);
            if (readTimeLeft > TimeSpan.Zero)
            {
                Schedule(readTimeLeft, TickPurpose.ReadDeadline);
            }
            else if (read is InFlightRead.Current)
            {
                Invalidate();
            }

            return;
        }

        _inFlight = new InFlightRead.Current(_clock.GetTimestamp());
        _eventPending = false;
        _mode = MonitorMode.Active;
        Schedule(ReadTimeout, TickPurpose.ReadDeadline);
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
        var read = _inFlight;
        _inFlight = null;
        if (read is null || _mode == MonitorMode.Suspended)
        {
            return;
        }

        // Completion and the deadline tick can reach the UI in either order.
        var isCurrent = read is InFlightRead.Current;
        var canUseResult = isCurrent && _clock.GetElapsedTime(read.StartedAt) < ReadTimeout;
        if (canUseResult)
        {
            Show(telemetry, _estimator.Update(telemetry), _chargeEstimator.Update(telemetry));
        }
        else if (isCurrent)
        {
            Invalidate();
        }

        if (_due is { Purpose: TickPurpose.Refresh })
        {
            // Preserve a refresh already scheduled by an event or resume.
            return;
        }

        if (_eventPending || !canUseResult)
        {
            Schedule(_mode == MonitorMode.WaitingForUser ? IdleInterval : EventDelay);
        }
        else if (telemetry.NeedsRecheck && !_retriedConflict)
        {
            // Retry a transient conflict once per streak to avoid rapid polling on persistent conflicts.
            _retriedConflict = true;
            Schedule(EventDelay);
        }
        else
        {
            _retriedConflict = telemetry.NeedsRecheck;
            Schedule(telemetry.State is PowerState.Discharging ? RuntimeEstimator.DischargeRefreshInterval : IdleInterval);
        }
    }

    private void Show(BatteryTelemetry telemetry, RuntimeEstimate estimate, ChargeEstimate chargeEstimate = default)
    {
        var presentation = TrayPresentation.FromTelemetry(telemetry, estimate, chargeEstimate);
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

    /// <summary>Stops the timer and suppresses callbacks from queued work or reads still in flight.</summary>
    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
    }

    private enum MonitorMode
    {
        Active,
        Suspended,
        WaitingForUser
    }

    private enum TickPurpose
    {
        Refresh,
        ReadDeadline
    }

    private readonly record struct ScheduledTick(long ScheduledAt, TimeSpan Delay, TickPurpose Purpose);

    private closed record InFlightRead(long StartedAt)
    {
        public sealed record Current(long StartedAt) : InFlightRead(StartedAt);
        public sealed record Invalidated(long StartedAt) : InFlightRead(StartedAt);
    }
}
