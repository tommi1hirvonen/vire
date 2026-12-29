namespace Vire;

/// <summary>Starts a single tray application instance per Windows session.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Keep the named mutex alive throughout the message loop to detect duplicate launches.
        using var instance = new Mutex(initiallyOwned: false, @"Local\Vire.Tray.88F0B785", out var created);
        if (!created)
        {
            return;
        }

        ApplicationConfiguration.Initialize();
        using var application = new TrayApplicationContext(() => Task.Run(WindowsBatteryTelemetry.Read));
        Application.Run(application);
    }
}
