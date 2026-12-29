using Xunit;

/// <summary>A deterministic test clock that drives one one-shot timer without background work.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long _timestamp;
    private ManualTimer? _timer;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => _timestamp;

    /// <summary>Moves the clock and invokes a due timer callback synchronously on the calling thread.</summary>
    public void Advance(TimeSpan interval)
    {
        _timestamp += interval.Ticks;
        _timer?.FireIfDue();
    }

    /// <summary>Sets the single timer driven by <see cref="Advance"/>. Only one-shot timers are supported.</summary>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _timer = new ManualTimer(this, callback, state);
        _timer.Change(dueTime, period);
        return _timer;
    }

    private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
    {
        private long? _due;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Assert.Equal(Timeout.InfiniteTimeSpan, period);
            _due = dueTime == Timeout.InfiniteTimeSpan ? null : owner._timestamp + dueTime.Ticks;
            return true;
        }

        public void FireIfDue()
        {
            if (_due <= owner._timestamp)
            {
                _due = null;
                callback(state);
            }
        }

        public void Dispose() => _due = null;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
