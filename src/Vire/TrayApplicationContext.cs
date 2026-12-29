using Vire.Core;

namespace Vire;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly Dictionary<(TrayIconVariant Variant, bool Light), Icon> _icons = LoadIcons();
    private readonly ContextMenuStrip _menu;
    private readonly BatteryMonitor _monitor;
    private readonly SystemNotificationWindow _notifications;
    private readonly ITaskbarMode _taskbarMode;
    private TrayIconVariant _variant = TrayIconVariant.Neutral;
    private bool _stopped;

    internal NotifyIcon TrayIcon { get; }
    internal nint NotificationHandle => _notifications.Handle;

    internal TrayApplicationContext(
        Func<Task<BatteryTelemetry>> read,
        Func<SynchronizationContext, Action<bool>, ITaskbarMode>? createTaskbarMode = null)
    {
        try
        {
            _menu = new ContextMenuStrip();
            _menu.Items.Add("Exit", null, (_, _) => ExitThread());
            TrayIcon = new NotifyIcon();
            TrayIcon.ContextMenuStrip = _menu;

            var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _taskbarMode = createTaskbarMode is null
                ? new WindowsTaskbarMode(ui, UpdateTaskbarMode)
                : createTaskbarMode(ui, UpdateTaskbarMode);
            UpdateTaskbarMode(_taskbarMode.IsLight);
            _monitor = new BatteryMonitor(TimeProvider.System, ui, read, Show);
            _notifications = new SystemNotificationWindow(_monitor, ExitThread, _taskbarMode.Refresh);
            _monitor.Start();
            TrayIcon.Visible = true;
        }
        catch
        {
            Stop();
            throw;
        }
    }

    private static Dictionary<(TrayIconVariant Variant, bool Light), Icon> LoadIcons()
    {
        var icons = new Dictionary<(TrayIconVariant Variant, bool Light), Icon>();
        try
        {
            foreach (var variant in Enum.GetValues<TrayIconVariant>())
            {
                icons.Add((variant, false), new Icon(typeof(TrayApplicationContext), $"Icons.{variant}.Dark.ico"));
                icons.Add((variant, true), new Icon(typeof(TrayApplicationContext), $"Icons.{variant}.Light.ico"));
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

        _variant = presentation.Icon;
        UpdateTaskbarMode(_taskbarMode.IsLight);
    }

    private void UpdateTaskbarMode(bool isLight)
    {
        if (_stopped)
        {
            return;
        }

        var icon = _icons[(_variant, isLight)];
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
        _taskbarMode?.Dispose();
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
