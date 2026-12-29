using Vire.Core;

namespace Vire;

/// <summary>Owns the tray icon, battery monitor, and Windows subscriptions for the WinForms message loop.</summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly Stack<IDisposable> _ownedResources = new();
    private readonly Dictionary<(TrayIconVariant Variant, bool Light), Icon> _icons;
    private readonly SystemNotificationWindow _notifications;
    private readonly ITaskbarMode _taskbarMode;
    private TrayIconVariant _variant = TrayIconVariant.Neutral;
    private bool _stopped;

    /// <summary>The live tray icon exposed for smoke tests. The context owns its lifetime.</summary>
    internal NotifyIcon TrayIcon { get; }
    /// <summary>Handle of the hidden window used to dispatch simulated Windows messages in smoke tests.</summary>
    internal nint NotificationHandle => _notifications.Handle;

    /// <summary>Starts the tray application with the supplied telemetry reader and optional taskbar mode factory.</summary>
    internal TrayApplicationContext(
        Func<Task<BatteryTelemetry>> read,
        Func<SynchronizationContext, Action<bool>, ITaskbarMode>? createTaskbarMode = null)
    {
        try
        {
            _icons = LoadIcons();
            var menu = Own(new ContextMenuStrip());
            menu.Items.Add("Exit", null, (_, _) => ExitThread());
            TrayIcon = Own(new NotifyIcon());
            TrayIcon.ContextMenuStrip = menu;

            var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _taskbarMode = Own(createTaskbarMode is null
                ? new WindowsTaskbarMode(ui, UpdateTaskbarMode)
                : createTaskbarMode(ui, UpdateTaskbarMode));
            UpdateTaskbarMode(_taskbarMode.IsLight);
            var monitor = Own(new BatteryMonitor(TimeProvider.System, ui, read, Show));
            _notifications = Own(new SystemNotificationWindow(monitor, ExitThread, _taskbarMode.Refresh));
            monitor.Start();
            TrayIcon.Visible = true;
        }
        catch
        {
            Stop();
            throw;
        }
    }

    private T Own<T>(T resource) where T : IDisposable
    {
        // Track resources as they are acquired so startup failure uses the same cleanup path as exit.
        _ownedResources.Push(resource);
        return resource;
    }

    private Dictionary<(TrayIconVariant Variant, bool Light), Icon> LoadIcons()
    {
        var icons = new Dictionary<(TrayIconVariant Variant, bool Light), Icon>();
        foreach (var variant in Enum.GetValues<TrayIconVariant>())
        {
            icons.Add((variant, false), Own(new Icon(typeof(TrayApplicationContext), $"Icons.{variant}.Dark.ico")));
            icons.Add((variant, true), Own(new Icon(typeof(TrayApplicationContext), $"Icons.{variant}.Light.ico")));
        }

        return icons;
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
        // Stop notifications and polling before disposing the tray icon and its images.
        while (_ownedResources.TryPop(out var resource))
        {
            resource.Dispose();
        }
    }
}
