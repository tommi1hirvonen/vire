using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Vire;

/// <summary>Tracks the taskbar color mode for selecting a tray icon palette.</summary>
internal interface ITaskbarMode : IDisposable
{
    /// <summary>The last known mode, with dark used as the initial fallback.</summary>
    bool IsLight { get; }
    /// <summary>Checks for a mode change and updates the consumer if the mode has changed.</summary>
    void Refresh();
}

/// <summary>Watches the current user's Windows system theme and reports changes on the UI thread.</summary>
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
    private readonly Lock _callbackLock = new();
    private RegistryKey? _key;
    private RegisteredWaitHandle? _wait;
    private bool _disposed;

    /// <inheritdoc />
    public bool IsLight { get; private set; }

    /// <param name="ui">Receives refresh work from registry callbacks.</param>
    /// <param name="changed">Receives each newly detected mode after initialization.</param>
    /// <param name="themesPath">The registry key containing the Personalize subkey.</param>
    /// <param name="fallbackPath">An ancestor to watch if the themes key cannot be watched.</param>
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

    /// <inheritdoc />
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

        if (ReadMode() is { } isLight && isLight != IsLight)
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
        // Watch a subtree so creating or replacing Personalize also triggers a refresh.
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

    /// <summary>Prevents further UI notifications and releases the registry watch.</summary>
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
