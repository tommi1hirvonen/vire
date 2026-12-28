using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Vire;
using Vire.Core;
using Xunit;
using PowerState = Vire.Core.PowerState;

namespace Vire.Windows.Tests;

public sealed partial class TraySmoke
{
    public static bool Enabled => Environment.GetEnvironmentVariable("VIRE_RUN_TRAY_SMOKE") == "1";

    [Theory(Skip = "Set VIRE_RUN_TRAY_SMOKE=1 in an interactive Windows session.", SkipUnless = nameof(Enabled))]
    [Trait("Category", "TraySmoke")]
    [InlineData(true)]
    [InlineData(false)]
    public void TrayLifecycle(bool exitThroughMenu)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                RunContext(exitThroughMenu);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The tray message loop did not exit.");
        failure?.Throw();
    }

    private static void RunContext(bool exitThroughMenu)
    {
        const uint queryEndSession = 0x11;
        const uint endSession = 0x16;
        const uint powerBroadcast = 0x218;
        const int powerStatusChange = 0xA;
        (BatteryTelemetry Telemetry, string Status, string Fill)[] readings =
        [
            (new(new PowerState.Discharging(), new(89), TimeSpan.FromHours(2)), "Discharging", "ffffffff"),
            (new(new PowerState.Charging(), new(90)), "Charging", "ffc9a8ff"),
            (new(new PowerState.Connected(), new(100)), "Connected to power", "ff65ddc4"),
            (new(new PowerState.Connected(), new(80)), "Connected to power", "ff281f38"),
            (new(new PowerState.Discharging(), new(88)), "Discharging", "ffffffff")
        ];
        var reading = 0;
        using var context = new TrayApplicationContext(() => Task.FromResult(readings[reading].Telemetry));
        var window = context.NotificationHandle;
        using var timer = new System.Windows.Forms.Timer { Interval = 100 };
        ExceptionDispatchInfo? failure = null;
        var deadline = Environment.TickCount64 + 5000;

        timer.Tick += (_, _) =>
        {
            try
            {
                Assert.True(Environment.TickCount64 < deadline, "The tray tooltip did not update in time.");
                var (telemetry, status, fill) = readings[reading];
                if (!context.TrayIcon.Text.Contains($"{telemetry.Percentage?.Value}%"))
                {
                    return;
                }

                Assert.Contains(status, context.TrayIcon.Text);
                using var bitmap = context.TrayIcon.Icon!.ToBitmap();
                Assert.Equal(fill, bitmap.GetPixel(bitmap.Width * 6 / 16, bitmap.Height * 6 / 16).Name);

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
                    SendMessage(window, powerBroadcast, 7, 0);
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
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial int IsWindow(nint window);
}
