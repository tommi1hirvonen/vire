using Vire;
using Vire.Core;
using PowerState = Vire.Core.PowerState;

internal static class MonitorChecks
{
    internal static void Run()
    {
        var clock = new ManualTimeProvider();
        var ui = new TestContext();
        var updates = new List<string>();
        var reads = new Queue<TaskCompletionSource<BatteryTelemetry>>();
        var battery = new BatteryTelemetry(new PowerState.Discharging(), new(89), TimeSpan.FromHours(2));
        using var monitor = new BatteryMonitor(clock, ui, () =>
        {
            var read = new TaskCompletionSource<BatteryTelemetry>();
            reads.Enqueue(read);
            return read.Task;
        }, updates.Add);

        monitor.Start();
        Advance(TimeSpan.Zero);
        Complete(battery);
        Check.True(updates[^1].Contains("Estimated remaining"));

        Advance(RuntimeEstimator.DischargeRefreshInterval);
        Complete(battery);
        Check.Equal(2, updates.Count); // An unchanged reading does not repaint.

        monitor.PowerChanged(sourceChanged: false);
        monitor.PowerChanged(sourceChanged: false);
        Advance(TimeSpan.FromMilliseconds(150));
        Check.Equal(1, reads.Count);
        monitor.PowerChanged(sourceChanged: true);
        Advance(TimeSpan.FromMilliseconds(150));
        Check.Equal(1, reads.Count);
        Complete(battery with { Percentage = new(88) });
        Check.True(updates[^1].Contains("unavailable"));

        Advance(TimeSpan.FromMilliseconds(150));
        reads.Dequeue().SetException(new InvalidOperationException("Simulated telemetry failure"));
        ui.Drain();
        Check.True(updates[^1].Contains("unavailable"));
        Advance(TimeSpan.FromMinutes(2));
        Complete(battery);

        monitor.PowerChanged(sourceChanged: false);
        Advance(TimeSpan.FromMilliseconds(150));
        Complete(new BatteryTelemetry(new PowerState.Unavailable(), NeedsRecheck: true));
        Advance(TimeSpan.FromMilliseconds(150));
        Complete(new BatteryTelemetry(new PowerState.Unavailable(), NeedsRecheck: true));
        Advance(TimeSpan.FromMilliseconds(150));
        Check.Equal(0, reads.Count); // A repeating conflict returns to normal polling.

        monitor.PowerChanged(sourceChanged: false);
        Advance(TimeSpan.FromMilliseconds(150));
        monitor.Suspend();
        Complete(battery);
        Check.True(updates[^1].Contains("unavailable"));
        Advance(TimeSpan.FromMinutes(10));
        Check.Equal(0, reads.Count);
        monitor.Resume(unattended: true);
        Advance(TimeSpan.Zero);
        Check.Equal(0, reads.Count);
        monitor.DisplayOn();
        Advance(TimeSpan.Zero);
        Complete(battery);
        Check.True(updates[^1].Contains("Estimated remaining"));

        Advance(RuntimeEstimator.DischargeRefreshInterval);
        Advance(TimeSpan.FromSeconds(10));
        Check.True(updates[^1].Contains("unavailable"));
        Advance(TimeSpan.FromMinutes(1));
        Complete(battery);
        Check.True(updates[^1].Contains("unavailable"));
        Advance(TimeSpan.FromMilliseconds(150));
        Complete(battery);
        Check.True(updates[^1].Contains("Estimated remaining"));

        Advance(RuntimeEstimator.DischargeRefreshInterval);
        var lastText = updates[^1];
        monitor.Dispose();
        Complete(battery with { Percentage = new(30) });
        Check.Equal(lastText, updates[^1]);

        void Advance(TimeSpan elapsed)
        {
            clock.Advance(elapsed);
            ui.Drain();
        }

        void Complete(BatteryTelemetry telemetry)
        {
            Check.Equal(1, reads.Count);
            reads.Dequeue().SetResult(telemetry);
            ui.Drain();
        }
    }

    private sealed class TestContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> _work = new();

        public override void Post(SendOrPostCallback callback, object? state) => _work.Enqueue((callback, state));

        internal void Drain()
        {
            while (_work.TryDequeue(out var item))
            {
                item.Callback(item.State);
            }
        }
    }
}
