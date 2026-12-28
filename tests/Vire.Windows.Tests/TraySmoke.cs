using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Vire;
using Vire.Core;
using PowerState = Vire.Core.PowerState;

internal static partial class TraySmoke
{
    internal static void Run()
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                RunContext(exitThroughMenu: true);
                RunContext(exitThroughMenu: false);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Check.True(thread.Join(TimeSpan.FromSeconds(15)));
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
                Check.True(Environment.TickCount64 < deadline);
                if (!context.TrayIcon.Text.Contains($"{percentage}%"))
                {
                    return;
                }

                if (!resumed)
                {
                    Check.True(IsWindow(window) != 0);
                    Check.True(context.TrayIcon.Visible);
                    Check.Equal<nint>(1, SendMessage(window, queryEndSession, 0, 0));
                    SendMessage(window, endSession, 0, 0);
                    Check.True(IsWindow(window) != 0);
                    SendMessage(window, powerBroadcast, 4, 0);
                    Check.True(context.TrayIcon.Text.Contains("unavailable"));

                    percentage = 88;
                    resumed = true;
                    SendMessage(window, powerBroadcast, 7, 0);
                    return;
                }

                timer.Stop();
                if (exitThroughMenu)
                {
                    var exitItem = context.TrayIcon.ContextMenuStrip!.Items[0];
                    Check.Equal("Exit", exitItem.Text);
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
        Check.Equal(0, IsWindow(window));
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial int IsWindow(nint window);
}
