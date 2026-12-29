using System.Threading.Channels;
using Vire.Core;
using Xunit;
using PowerState = Vire.Core.PowerState;

namespace Vire.Windows.Tests;

/// <summary>Exercises polling and races by controlling the clock, telemetry completion, and UI dispatch separately.</summary>
public sealed class BatteryMonitorTests : IDisposable
{
    private static readonly TimeSpan EventDelay = TimeSpan.FromMilliseconds(150);
    private static readonly BatteryTelemetry Battery = new(new PowerState.Discharging(), new(89), TimeSpan.FromHours(2));
    private static readonly BatteryTelemetry Charging = new(new PowerState.Charging(), new(90),
        RemainingEnergy: new(54_000))
    {
        ExternalPower = true,
        FullChargeEnergy = new(60_000),
        ReportedCharge = new(12_000)
    };

    private readonly ManualTimeProvider _clock = new();
    private readonly TestContext _ui = new();
    private readonly List<TrayPresentation> _updates = [];
    private readonly Queue<TaskCompletionSource<BatteryTelemetry>> _reads = new();
    private readonly BatteryMonitor _monitor;

    public BatteryMonitorTests()
    {
        _monitor = new BatteryMonitor(_clock, _ui, () =>
        {
            var read = new TaskCompletionSource<BatteryTelemetry>(TaskCreationOptions.RunContinuationsAsynchronously);
            _reads.Enqueue(read);
            return read.Task;
        }, _updates.Add);
    }

    [Fact]
    public async Task StartsImmediatelyAndPollsWithoutRepaintingUnchangedText()
    {
        await StartAsync();
        Advance(RuntimeEstimator.DischargeRefreshInterval);
        await CompleteAsync(Battery);
        Assert.Equal(2, _updates.Count);
    }

    [Fact]
    public async Task CoalescedEventsKeepOneReadInFlightAndRejectResultFromBeforeSourceChange()
    {
        await StartAsync();
        _monitor.PowerChanged(sourceChanged: false);
        _monitor.PowerChanged(sourceChanged: false);
        Advance(EventDelay);
        Assert.Single(_reads);

        _monitor.PowerChanged(sourceChanged: true);
        Advance(EventDelay);
        Assert.Single(_reads);
        await CompleteAsync(new BatteryTelemetry(new PowerState.Charging(), new(88)));
        AssertUnavailable();
        Advance(EventDelay);
        await CompleteAsync(Battery);
        AssertEstimate();
    }

    [Fact]
    public async Task QueuedPollTickHonorsARescheduledRefresh()
    {
        await StartAsync();
        // Leave the original poll queued while a power event replaces its schedule.
        _clock.Advance(RuntimeEstimator.DischargeRefreshInterval);
        _monitor.PowerChanged(sourceChanged: false);
        var partialDelay = EventDelay / 2;
        _clock.Advance(partialDelay);

        _ui.DispatchNext();
        Assert.Empty(_reads);
        var lastMillisecond = TimeSpan.FromMilliseconds(1);
        Advance(EventDelay - partialDelay - lastMillisecond);
        Assert.Empty(_reads);

        Advance(lastMillisecond);
        await CompleteAsync(Battery);
    }

    [Fact]
    public async Task PresentationTracksBatteryAndExternalPower()
    {
        await StartAsync();
        (BatteryTelemetry Telemetry, TrayIconVariant Icon)[] readings =
        [
            (new(new PowerState.Charging()), TrayIconVariant.Charging),
            (new(new PowerState.Charging(), new(100)), TrayIconVariant.Charging),
            (new(new PowerState.Connected(), new(100)), TrayIconVariant.Full),
            (new(new PowerState.Connected(), new(80)), TrayIconVariant.Connected),
            (new(new PowerState.Connected()), TrayIconVariant.Connected),
            (new(new PowerState.Unavailable()) { ExternalPower = true }, TrayIconVariant.Connected),
            (new(new PowerState.Unavailable()) { ExternalPower = false }, TrayIconVariant.Neutral),
            (new(new PowerState.NoBattery()), TrayIconVariant.Neutral),
            (new(new PowerState.NoBattery()) { ExternalPower = true }, TrayIconVariant.Connected),
            (Battery with { Percentage = new(100) }, TrayIconVariant.Discharging)
        ];

        foreach (var (telemetry, icon) in readings)
        {
            RequestRefresh();
            await CompleteAsync(telemetry);
            Assert.Equal(icon, _updates[^1].Icon);
        }

        Assert.Equal(2 + readings.Length, _updates.Count);
    }

    [Fact]
    public async Task FailedReadClearsTheEstimateAndRetries()
    {
        await StartAsync();
        RequestRefresh();
        TakeRead().SetException(new InvalidOperationException("Simulated telemetry failure"));
        await _ui.DispatchNextAsync();
        AssertUnavailable();

        Advance(TimeSpan.FromMinutes(2));
        await CompleteAsync(Battery);
        AssertEstimate();
    }

    [Fact]
    public async Task ChargingEstimateRefreshesAndClearsAsPowerStatusChanges()
    {
        await StartAsync();
        RequestRefresh();
        await CompleteAsync(Charging);
        Assert.Contains("Estimated until full: 49 min", _updates[^1].Text);

        Advance(TimeSpan.FromMinutes(2));
        await CompleteAsync(Charging with { Percentage = new(91), RemainingEnergy = new(54_600) });
        Assert.Contains("Estimated until full: 44 min", _updates[^1].Text);

        RequestRefresh();
        await CompleteAsync(Charging with { State = new PowerState.Connected() });
        Assert.Equal("Vire\n90%\nConnected to power", _updates[^1].Text);

        RequestRefresh();
        await CompleteAsync(Charging);
        Assert.Contains("Estimated until full", _updates[^1].Text);
        RequestRefresh();
        await CompleteAsync(Charging with { Percentage = new(100) });
        Assert.Equal("Vire\n100%\nCharging", _updates[^1].Text);

        RequestRefresh();
        await CompleteAsync(Charging);
        _monitor.PowerChanged(sourceChanged: true);
        AssertUnavailable();
        Advance(EventDelay);
        await CompleteAsync(Battery);
        AssertEstimate();
        Assert.DoesNotContain("until full", _updates[^1].Text);
    }

    [Fact]
    public async Task ChargingEstimateDisappearsWhenTelemetryFails()
    {
        await StartAsync();
        RequestRefresh();
        await CompleteAsync(Charging);
        Assert.Contains("Estimated until full", _updates[^1].Text);
        RequestRefresh();
        TakeRead().SetException(new InvalidOperationException("Simulated telemetry failure"));
        await _ui.DispatchNextAsync();
        AssertUnavailable();
        Assert.DoesNotContain("until full", _updates[^1].Text);

        Advance(TimeSpan.FromMinutes(2));
        await CompleteAsync(Charging);
        Assert.Contains("Estimated until full", _updates[^1].Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChargingReadingFromBeforeTimeoutOrSuspendIsDiscarded(bool suspend)
    {
        await StartAsync();
        RequestRefresh();
        await CompleteAsync(Charging);
        RequestRefresh();
        if (suspend)
        {
            _monitor.Suspend();
        }
        else
        {
            Advance(TimeSpan.FromSeconds(10));
        }

        AssertUnavailable();
        await CompleteAsync(Charging);
        AssertUnavailable();

        if (suspend)
        {
            _monitor.Resume(unattended: false);
        }

        Advance(EventDelay);
        await CompleteAsync(Charging with { ReportedCharge = null });
        Assert.Contains("Estimating time to full", _updates[^1].Text);
    }

    [Fact]
    public async Task RepeatedConflictReturnsToNormalPolling()
    {
        await StartAsync();
        var conflict = new BatteryTelemetry(new PowerState.Unavailable(), NeedsRecheck: true);
        RequestRefresh();
        await CompleteAsync(conflict);
        Advance(EventDelay);
        await CompleteAsync(conflict);
        Advance(EventDelay);
        Assert.Empty(_reads);
    }

    [Fact]
    public async Task SuspendInvalidatesInFlightReadAndDisplayOnRefreshesAfterUnattendedResume()
    {
        await StartAsync();
        RequestRefresh();
        _monitor.Suspend();
        await CompleteAsync(Battery);
        AssertUnavailable();

        Advance(TimeSpan.FromMinutes(10));
        Assert.Empty(_reads);
        _monitor.Resume(unattended: true);
        Advance(TimeSpan.Zero);
        Assert.Empty(_reads);

        _monitor.DisplayOn();
        Advance(TimeSpan.Zero);
        await CompleteAsync(Battery);
        AssertEstimate();
    }

    [Fact]
    public async Task TimedOutReadIsDiscardedAndNextReadingRestoresEstimate()
    {
        await StartAsync();
        Advance(RuntimeEstimator.DischargeRefreshInterval);
        Advance(TimeSpan.FromSeconds(10));
        AssertUnavailable();
        Advance(TimeSpan.FromMinutes(1));
        await CompleteAsync(Battery);
        AssertUnavailable();

        Advance(EventDelay);
        await CompleteAsync(Battery);
        AssertEstimate();
    }

    [Fact]
    public async Task CompletionDispatchedAtDeadlineIsDiscardedBeforeTheTimeoutTick()
    {
        await StartAsync();
        RequestRefresh();
        TakeRead().SetResult(Battery with { Percentage = new(30) });
        var dispatchCompletion = await _ui.TakeNextAsync();

        // Dispatch the completion at the deadline with the timeout tick still queued.
        _clock.Advance(TimeSpan.FromSeconds(10));
        Assert.True(_ui.HasWork);
        dispatchCompletion();
        AssertUnavailable();

        _ui.DispatchNext();
        Assert.Empty(_reads);
        Advance(EventDelay);
        await CompleteAsync(Battery);
        AssertEstimate();
    }

    [Fact]
    public async Task PowerEventsDuringTimedOutReadWaitForItToFinish()
    {
        await StartAsync();
        Advance(RuntimeEstimator.DischargeRefreshInterval);
        Advance(TimeSpan.FromSeconds(10));
        AssertUnavailable();
        int updateCount = _updates.Count;

        _monitor.PowerChanged(sourceChanged: false);
        Advance(EventDelay);
        _monitor.PowerChanged(sourceChanged: true);
        Advance(EventDelay);
        Assert.Single(_reads);

        await CompleteAsync(Battery);
        Assert.Equal(updateCount, _updates.Count);

        Advance(EventDelay);
        await CompleteAsync(Battery);
        AssertEstimate();
    }

    [Fact]
    public async Task DisposalIgnoresQueuedTelemetryCompletion()
    {
        await StartAsync();
        Advance(RuntimeEstimator.DischargeRefreshInterval);
        int updateCount = _updates.Count;
        TakeRead().SetResult(Battery with { Percentage = new(30) });
        var dispatchCompletion = await _ui.TakeNextAsync();
        _monitor.Dispose();

        dispatchCompletion();
        Assert.Equal(updateCount, _updates.Count);
    }

    [Fact]
    public void ReadFinishingAfterDisposalDoesNotPostAnUpdate()
    {
        var clock = new ManualTimeProvider();
        var ui = new TestContext();
        var updates = new List<TrayPresentation>();
        BatteryMonitor? monitor = null;
        using (monitor = new BatteryMonitor(clock, ui, () =>
        {
            monitor!.Dispose();
            return Task.FromResult(Battery);
        }, updates.Add))
        {
            monitor.Start();
            clock.Advance(TimeSpan.Zero);
            ui.DispatchNext();
            Assert.False(ui.HasWork);
            Assert.Contains("unavailable", Assert.Single(updates).Text);
        }
    }

    private async Task StartAsync()
    {
        _monitor.Start();
        Advance(TimeSpan.Zero);
        await CompleteAsync(Battery);
        AssertEstimate();
    }

    private void RequestRefresh()
    {
        _monitor.PowerChanged(sourceChanged: false);
        Advance(EventDelay);
    }

    private void Advance(TimeSpan elapsed)
    {
        _clock.Advance(elapsed);
        _ui.Drain();
    }

    private async Task CompleteAsync(BatteryTelemetry telemetry)
    {
        TakeRead().SetResult(telemetry);
        await _ui.DispatchNextAsync();
    }

    private TaskCompletionSource<BatteryTelemetry> TakeRead()
    {
        Assert.Single(_reads);
        return _reads.Dequeue();
    }

    private void AssertEstimate()
    {
        Assert.Contains("Estimated remaining", _updates[^1].Text);
        Assert.Equal(TrayIconVariant.Discharging, _updates[^1].Icon);
    }

    private void AssertUnavailable()
    {
        Assert.Contains("unavailable", _updates[^1].Text);
        Assert.Equal(TrayIconVariant.Neutral, _updates[^1].Icon);
    }

    public void Dispose() => _monitor.Dispose();

    private sealed class TestContext : SynchronizationContext
    {
        private readonly Channel<Action> _work = Channel.CreateUnbounded<Action>();

        public bool HasWork => _work.Reader.TryPeek(out _);

        public override void Post(SendOrPostCallback callback, object? state) =>
            _work.Writer.TryWrite(() => callback(state));

        public void DispatchNext()
        {
            Assert.True(_work.Reader.TryRead(out var dispatch));
            dispatch();
        }

        public void Drain()
        {
            while (_work.Reader.TryRead(out var dispatch))
            {
                dispatch();
            }
        }

        public async Task DispatchNextAsync() => (await TakeNextAsync())();

        /// <summary>Dequeues a callback so the test can control when it is dispatched.</summary>
        public async Task<Action> TakeNextAsync()
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Xunit.TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            return await _work.Reader.ReadAsync(timeout.Token);
        }
    }
}
