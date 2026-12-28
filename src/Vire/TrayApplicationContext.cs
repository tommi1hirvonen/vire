using Vire.Core;

namespace Vire;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly Dictionary<TrayIconVariant, Icon> _icons = LoadIcons();
    private readonly ContextMenuStrip _menu;
    private readonly BatteryMonitor _monitor;
    private readonly SystemNotificationWindow _notifications;
    private bool _stopped;

    internal NotifyIcon TrayIcon { get; }
    internal nint NotificationHandle => _notifications.Handle;

    internal TrayApplicationContext(Func<Task<BatteryTelemetry>> read)
    {
        try
        {
            _menu = new ContextMenuStrip();
            _menu.Items.Add("Exit", null, (_, _) => ExitThread());
            TrayIcon = new NotifyIcon();
            TrayIcon.Icon = _icons[TrayIconVariant.Neutral];
            TrayIcon.ContextMenuStrip = _menu;

            var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _monitor = new BatteryMonitor(TimeProvider.System, ui, read, Show);
            _notifications = new SystemNotificationWindow(_monitor, ExitThread);
            _monitor.Start();
            TrayIcon.Visible = true;
        }
        catch
        {
            Stop();
            throw;
        }
    }

    private static Dictionary<TrayIconVariant, Icon> LoadIcons()
    {
        var icons = new Dictionary<TrayIconVariant, Icon>();
        try
        {
            foreach (var variant in Enum.GetValues<TrayIconVariant>())
            {
                icons.Add(variant, new Icon(typeof(TrayApplicationContext), $"Icons.{variant}.ico"));
            }

            return icons;
        }
        catch
        {
            foreach (var icon in icons.Values)
            {
                icon.Dispose();
            }

            throw;
        }
    }

    private void Show(TrayPresentation presentation)
    {
        if (TrayIcon.Text != presentation.Text)
        {
            TrayIcon.Text = presentation.Text;
        }

        var icon = _icons[presentation.Icon];
        if (TrayIcon.Icon != icon)
        {
            TrayIcon.Icon = icon;
        }
    }

    protected override void ExitThreadCore()
    {
        Stop();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Stop();
        }

        base.Dispose(disposing);
    }

    private void Stop()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        _monitor?.Dispose();
        _notifications?.Dispose();
        TrayIcon?.Dispose();
        _menu?.Dispose();
        foreach (var icon in _icons.Values)
        {
            icon.Dispose();
        }
    }
}
