namespace Vire;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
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
