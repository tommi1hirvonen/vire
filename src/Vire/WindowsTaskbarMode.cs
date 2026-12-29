using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Vire;

internal interface ITaskbarMode : IDisposable
{
    bool IsLight { get; }
    void Refresh();
}

internal sealed partial class WindowsTaskbarMode : ITaskbarMode
{
    private const string ThemesParent = @"Software\Microsoft\Windows\CurrentVersion";
    private const string ThemesPath = ThemesParent + @"\Themes";
    private const uint NotifyName = 1;
    private const uint NotifyLastSet = 4;
    private const uint NotifyThreadAgnostic = 0x10000000;

    private readonly SynchronizationContext _ui;
    private readonly Action<bool> _changed;
    private readonly string _themesPath;
    private readonly string? _fallbackPath;
    private readonly AutoResetEvent _signal = new(false);
    private readonly object _callbackLock = new();
    private RegistryKey? _key;
    private RegisteredWaitHandle? _wait;
    private bool _disposed;

    public bool IsLight { get; private set; }

    internal WindowsTaskbarMode(
        SynchronizationContext ui, Action<bool> changed,
        string themesPath = ThemesPath, string? fallbackPath = ThemesParent)
    {
        _ui = ui;
        _changed = changed;
        _themesPath = themesPath;
        _fallbackPath = fallbackPath;
        Watch();
        IsLight = ReadMode() ?? false;
    }

    public void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        if (_wait is null)
        {
            Watch();
        }

        if (ReadMode() is bool isLight && isLight != IsLight)
        {
            IsLight = isLight;
            _changed(isLight);
        }
    }

    private bool? ReadMode()
    {
        try
        {
            using var personalize = Registry.CurrentUser.OpenSubKey(_themesPath + @"\Personalize");
            return personalize?.GetValue("SystemUsesLightTheme") switch
            {
                0 => false,
                1 => true,
                _ => null
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    private void Watch()
    {
        if (!ArmWatch())
        {
            _key?.Dispose();
            _key = Open(_themesPath);
            if (!ArmWatch())
            {
                _key?.Dispose();
                _key = _fallbackPath is null ? null : Open(_fallbackPath);
                if (!ArmWatch())
                {
                    _key?.Dispose();
                    _key = null;
                    return;
                }
            }
        }

        _wait = ThreadPool.RegisterWaitForSingleObject(
            _signal, OnRegistryChanged, null, Timeout.Infinite, executeOnlyOnce: true);
    }

    private bool ArmWatch() => _key is not null &&
        RegNotifyChangeKeyValue(_key.Handle, 1, NotifyName | NotifyLastSet | NotifyThreadAgnostic, _signal.SafeWaitHandle, 1) == 0;

    private static RegistryKey? Open(string path)
    {
        try
        {
            return Registry.CurrentUser.OpenSubKey(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    private void OnRegistryChanged(object? state, bool timedOut)
    {
        lock (_callbackLock)
        {
            if (!_disposed)
            {
                _ui.Post(_ =>
                {
                    if (!_disposed)
                    {
                        _wait = null;
                        // Rearm before reading so a change during the read queues another refresh.
                        Refresh();
                    }
                }, null);
            }
        }
    }

    public void Dispose()
    {
        lock (_callbackLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }
        _wait?.Unregister(null);
        _key?.Dispose();
        _signal.Dispose();
    }

    [LibraryImport("advapi32.dll")]
    private static partial int RegNotifyChangeKeyValue(
        SafeRegistryHandle key, int watchSubtree, uint filter, SafeWaitHandle signal, int asynchronous);
}
