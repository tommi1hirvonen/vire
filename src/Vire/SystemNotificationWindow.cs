using System.Runtime.InteropServices;

namespace Vire;

/// <summary>Receives power, session, and Explorer notifications through a hidden window on the tray thread.</summary>
internal sealed partial class SystemNotificationWindow : NativeWindow, IDisposable
{
    private const int WmQueryEndSession = 0x11;
    private const int WmEndSession = 0x16;
    private const int WmPowerBroadcast = 0x218;
    private const int Suspend = 0x4;
    private const int ResumeWithUser = 0x7;
    private const int PowerStatusChange = 0xA;
    private const int ResumeAutomatic = 0x12;
    private const int PowerSettingChange = 0x8013;
    // POWERBROADCAST_SETTING stores a GUID followed by the payload length and payload.
    private const int PowerSettingDataLengthOffset = 16;
    private const int PowerSettingDataOffset = 20;
    private const uint DeviceNotifyWindowHandle = 0;

    private static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private static readonly Guid PowerSource = new("5D3E9A59-E9D5-4B00-A6BD-FF34FF516548");
    private static readonly Guid BatteryPercentage = new("A7AD8041-B45A-4CAE-87A3-EECBB468A9E1");
    private static readonly Guid ConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    private readonly BatteryMonitor _monitor;
    private readonly Action _exit;
    private readonly Action _refreshTaskbarMode;
    private readonly nint[] _registrations;
    private readonly nint _suspendResumeRegistration;

    /// <summary>Creates the window and subscribes to power notifications for its lifetime.</summary>
    internal SystemNotificationWindow(BatteryMonitor monitor, Action exit, Action refreshTaskbarMode)
    {
        _monitor = monitor;
        _exit = exit;
        _refreshTaskbarMode = refreshTaskbarMode;
        CreateHandle(new CreateParams());
        _registrations =
        [
            RegisterPowerSettingNotification(Handle, in PowerSource, DeviceNotifyWindowHandle),
            RegisterPowerSettingNotification(Handle, in BatteryPercentage, DeviceNotifyWindowHandle),
            RegisterPowerSettingNotification(Handle, in ConsoleDisplayState, DeviceNotifyWindowHandle)
        ];
        // Modern Standby requires desktop apps to opt in to suspension notifications.
        _suspendResumeRegistration = RegisterSuspendResumeNotification(Handle, DeviceNotifyWindowHandle);
    }

    protected override void WndProc(ref Message message)
    {
        switch (message.Msg)
        {
            case WmQueryEndSession:
                // Allow logoff to proceed, but wait for WmEndSession to confirm it before exiting.
                message.Result = 1;
                return;
            case WmEndSession when message.WParam != 0:
                _exit();
                return;
            case WmPowerBroadcast:
                HandlePowerEvent(message.WParam, message.LParam);
                message.Result = 1;
                return;
            case var id when TaskbarCreated != 0 && id == TaskbarCreated:
                // Explorer may have recreated the taskbar with a different theme.
                _refreshTaskbarMode();
                break;
        }

        base.WndProc(ref message);
    }

    private void HandlePowerEvent(nint powerEvent, nint data)
    {
        switch (powerEvent)
        {
            case Suspend:
                _monitor.Suspend();
                break;
            case ResumeAutomatic:
                _refreshTaskbarMode();
                _monitor.Resume(unattended: IsSystemResumeAutomatic() != 0);
                break;
            case ResumeWithUser:
                _refreshTaskbarMode();
                _monitor.Resume(unattended: false);
                break;
            case PowerStatusChange:
                _monitor.PowerChanged(sourceChanged: false);
                break;
            case PowerSettingChange when data != 0:
                HandlePowerSetting(data);
                break;
        }
    }

    private void HandlePowerSetting(nint data)
    {
        var setting = Marshal.PtrToStructure<Guid>(data);
        if (setting == PowerSource)
        {
            _monitor.PowerChanged(sourceChanged: true);
        }
        else if (setting == BatteryPercentage)
        {
            _monitor.PowerChanged(sourceChanged: false);
        }
        else if (setting == ConsoleDisplayState && Marshal.ReadInt32(data, PowerSettingDataLengthOffset) >= 4 &&
            Marshal.ReadInt32(data, PowerSettingDataOffset) == 1)
        {
            _monitor.DisplayOn();
        }
    }

    /// <summary>Unregisters power notifications before releasing the window handle.</summary>
    public void Dispose()
    {
        if (_suspendResumeRegistration != 0)
        {
            _ = UnregisterSuspendResumeNotification(_suspendResumeRegistration);
        }

        foreach (var registration in _registrations)
        {
            if (registration != 0)
            {
                _ = UnregisterPowerSettingNotification(registration);
            }
        }

        DestroyHandle();
    }

    [LibraryImport("user32.dll")]
    private static partial nint RegisterPowerSettingNotification(nint recipient, in Guid setting, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UnregisterPowerSettingNotification(nint registration);

    [LibraryImport("user32.dll")]
    private static partial nint RegisterSuspendResumeNotification(nint recipient, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UnregisterSuspendResumeNotification(nint registration);

    [LibraryImport("kernel32.dll")]
    private static partial int IsSystemResumeAutomatic();

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegisterWindowMessage(string message);
}
