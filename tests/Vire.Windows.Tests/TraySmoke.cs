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
        var percentage = 89;
        using var context = new TrayApplicationContext(() => Task.FromResult(
            new BatteryTelemetry(new PowerState.Discharging(), new(percentage), TimeSpan.FromHours(2))));
        var window = context.NotificationHandle;
        using var timer = new System.Windows.Forms.Timer { Interval = 100 };
        ExceptionDispatchInfo? failure = null;
        var deadline = Environment.TickCount64 + 5000;
        var resumed = false;

        timer.Tick += (_, _) =>
        {
            try
            {
                Assert.True(Environment.TickCount64 < deadline, "The tray tooltip did not update in time.");
                if (!context.TrayIcon.Text.Contains($"{percentage}%"))
                {
                    return;
                }

                if (!resumed)
                {
                    Assert.NotEqual(0, IsWindow(window));
                    Assert.True(context.TrayIcon.Visible);
                    Assert.Equal<nint>(1, SendMessage(window, queryEndSession, 0, 0));
                    SendMessage(window, endSession, 0, 0);
                    Assert.NotEqual(0, IsWindow(window));
                    SendMessage(window, powerBroadcast, 4, 0);
                    Assert.Contains("unavailable", context.TrayIcon.Text);

                    percentage = 88;
                    resumed = true;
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
