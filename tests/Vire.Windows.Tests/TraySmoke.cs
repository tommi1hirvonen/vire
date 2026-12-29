using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Vire.Core;
using Xunit;
using PowerState = Vire.Core.PowerState;

namespace Vire.Windows.Tests;

/// <summary>Exercises the WinForms tray lifecycle with simulated telemetry in an interactive Windows session.</summary>
public sealed partial class TraySmoke
{
    /// <summary>Allows the smoke tests to run when explicitly enabled for the current process.</summary>
    public static bool Enabled => Environment.GetEnvironmentVariable("VIRE_RUN_TRAY_SMOKE") == "1";

    [Theory(Skip = "Set VIRE_RUN_TRAY_SMOKE=1 in an interactive Windows session.", SkipUnless = nameof(Enabled))]
    [Trait("Category", "TraySmoke")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TrayLifecycle(bool exitThroughMenu, bool lightTaskbar) =>
        RunOnStaThread(() => RunContext(exitThroughMenu, lightTaskbar));

    [Fact(Skip = "Set VIRE_RUN_TRAY_SMOKE=1 in an interactive Windows session.", SkipUnless = nameof(Enabled))]
    [Trait("Category", "TraySmoke")]
    public void DisposesTaskbarModeWhenStartupFails()
    {
        RunOnStaThread(() =>
        {
            var failure = new InvalidOperationException("Could not read the initial taskbar mode.");
            var mode = new FailingTaskbarMode(failure);

            var thrown = Assert.Throws<InvalidOperationException>(() =>
                new TrayApplicationContext(() => throw new UnreachableException(), (_, _) => mode));

            Assert.Same(failure, thrown);
            Assert.True(mode.Disposed);
        });
    }

    private static void RunOnStaThread(Action action)
    {
        // Propagate message-loop thread failures back to xUnit with their original stack traces.
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The tray test thread did not exit.");
        failure?.Throw();
    }

    private static void RunContext(bool exitThroughMenu, bool lightTaskbar)
    {
        const uint queryEndSession = 0x11;
        const uint endSession = 0x16;
        const uint powerBroadcast = 0x218;
        const int powerStatusChange = 0xA;
        const string white = "ffffffff";
        const string charcoal = "ff1e1e22";
        (BatteryTelemetry Telemetry, string Status, string DarkFill, string LightFill)[] readings =
        [
            (new(new PowerState.Discharging(), new(89), TimeSpan.FromHours(2)), "Discharging", white, charcoal),
            (new(new PowerState.Charging(), new(90), RemainingEnergy: new(54_000))
            {
                ExternalPower = true,
                FullChargeEnergy = new(60_000),
                ReportedCharge = new(12_000)
            }, "Charging", "ffc9a8ff", "ffc9a8ff"),
            (new(new PowerState.Connected(), new(100)), "Connected to power", "ff65ddc4", "ff65ddc4"),
            (new(new PowerState.Connected(), new(80)), "Connected to power", "ff281f38", "ffedebf2"),
            (new(new PowerState.Discharging(), new(88)), "Discharging", white, charcoal)
        ];
        var reading = 0;
        var readCount = 0;
        int? themeChangeReadCount = null;
        TestTaskbarMode? taskbarMode = null;
        using var context = new TrayApplicationContext(
            () =>
            {
                readCount++;
                return Task.FromResult(readings[reading].Telemetry);
            },
            (_, changed) => taskbarMode = new TestTaskbarMode(lightTaskbar, changed));
        var mode = Assert.IsType<TestTaskbarMode>(taskbarMode);
        AssertFill(context, lightTaskbar ? "ffedebf2" : "ff281f38");
        var window = context.NotificationHandle;
        var taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        Assert.NotEqual(0u, taskbarCreated);
        using var timer = new System.Windows.Forms.Timer { Interval = 250 };
        ExceptionDispatchInfo? failure = null;
        var deadline = Environment.TickCount64 + 5000;

        // Advance the scenario only after the current read has reached the real tray UI.
        timer.Tick += (_, _) =>
        {
            try
            {
                Assert.True(Environment.TickCount64 < deadline, "The tray tooltip did not update in time.");
                var (telemetry, status, darkFill, lightFill) = readings[reading];
                if (!context.TrayIcon.Text.Contains($"{telemetry.Percentage?.Value}%"))
                {
                    return;
                }

                Assert.Contains(status, context.TrayIcon.Text);
                if (telemetry.State is PowerState.Charging)
                {
                    Assert.Contains("Estimated until full: 49 min", context.TrayIcon.Text);
                }
                else
                {
                    Assert.DoesNotContain("until full", context.TrayIcon.Text);
                }

                AssertFill(context, mode.IsLight ? lightFill : darkFill);

                if (reading == 0 && themeChangeReadCount is null)
                {
                    var tooltip = context.TrayIcon.Text;
                    themeChangeReadCount = readCount;
                    mode.NextIsLight = !lightTaskbar;
                    mode.Refresh();
                    AssertFill(context, lightTaskbar ? darkFill : lightFill);
                    Assert.Equal(tooltip, context.TrayIcon.Text);

                    mode.NextIsLight = lightTaskbar;
                    SendMessage(window, taskbarCreated, 0, 0);
                    AssertFill(context, lightTaskbar ? lightFill : darkFill);
                    Assert.Equal(tooltip, context.TrayIcon.Text);
                    return;
                }

                if (reading == 0)
                {
                    Assert.Equal(themeChangeReadCount, readCount);
                }

                if (reading < readings.Length - 2)
                {
                    reading++;
                    SendMessage(window, powerBroadcast, powerStatusChange, 0);
                    return;
                }

                if (reading == readings.Length - 2)
                {
                    Assert.NotEqual(0, IsWindow(window));
                    Assert.True(context.TrayIcon.Visible);
                    Assert.Equal<nint>(1, SendMessage(window, queryEndSession, 0, 0));
                    SendMessage(window, endSession, 0, 0);
                    Assert.NotEqual(0, IsWindow(window));
                    SendMessage(window, powerBroadcast, 4, 0);
                    Assert.Contains("unavailable", context.TrayIcon.Text);

                    reading++;
                    mode.NextIsLight = !lightTaskbar;
                    SendMessage(window, powerBroadcast, 7, 0);
                    Assert.Equal(!lightTaskbar, mode.IsLight);
                    return;
                }

                timer.Stop();
                if (exitThroughMenu)
                {
                    var exitItem = context.TrayIcon.ContextMenuStrip!.Items[0];
                    Assert.Equal("Exit", exitItem.Text);
                    exitItem.PerformClick();
                }
                else
                {
                    SendMessage(window, endSession, 1, 0);
                }
            }
            catch (Exception exception)
            {
                timer.Stop();
                failure = ExceptionDispatchInfo.Capture(exception);
                context.ExitThread();
            }
        };

        timer.Start();
        Application.Run(context);
        failure?.Throw();
        Assert.Equal(0, IsWindow(window));
        Assert.True(mode.Disposed);
    }

    private static void AssertFill(TrayApplicationContext context, string expected)
    {
        using var bitmap = context.TrayIcon.Icon!.ToBitmap();
        Assert.Equal(expected, bitmap.GetPixel(bitmap.Width * 6 / 16, bitmap.Height * 6 / 16).Name);
    }

    private sealed class TestTaskbarMode(bool isLight, Action<bool> changed) : ITaskbarMode
    {
        public bool IsLight { get; private set; } = isLight;
        internal bool NextIsLight { get; set; } = isLight;
        internal bool Disposed { get; private set; }

        public void Refresh()
        {
            if (NextIsLight != IsLight)
            {
                IsLight = NextIsLight;
                changed(IsLight);
            }
        }

        public void Dispose() => Disposed = true;
    }

    private sealed class FailingTaskbarMode(InvalidOperationException failure) : ITaskbarMode
    {
        public bool IsLight => throw failure;
        internal bool Disposed { get; private set; }

        public void Refresh() { }

        public void Dispose() => Disposed = true;
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string message);

    [LibraryImport("user32.dll")]
    private static partial int IsWindow(nint window);
}
