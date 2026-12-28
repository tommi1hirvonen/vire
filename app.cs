
#:property AllowUnsafeBlocks=true

using System.Runtime.InteropServices;

Console.WriteLine("Native Windows Battery Diagnostic");
Console.WriteLine("Using CallNtPowerInformation / SystemBatteryState");
Console.WriteLine("Press Ctrl+C to exit.\n");

while (true)
{
    int result = Interop.CallNtPowerInformation(
        5, // SystemBatteryState
        IntPtr.Zero,
        0,
        out var battery,
        (uint)Marshal.SizeOf<Interop.SystemBatteryState>());

    if (result != 0)
    {
        Console.WriteLine($"API failed: NTSTATUS 0x{unchecked((uint)result):X8}");
        await Task.Delay(TimeSpan.FromSeconds(5));
        continue;
    }

    Console.WriteLine($"{DateTime.Now:HH:mm:ss}");
    Console.WriteLine($"Battery present: {battery.BatteryPresent}");
    Console.WriteLine($"AC online:       {battery.AcOnLine}");
    Console.WriteLine($"Charging:        {battery.Charging}");
    Console.WriteLine($"Discharging:     {battery.Discharging}");
    Console.WriteLine($"Remaining:       {battery.RemainingCapacity:N0} mWh");
    Console.WriteLine($"Maximum:         {battery.MaxCapacity:N0} mWh");
    Console.WriteLine($"Battery rate:    {battery.Rate:N0} mW");
    Console.Write("Estimated time:  ");

    if (battery.EstimatedTime is not uint.MaxValue and > 0)
    {
        var duration = TimeSpan.FromSeconds(battery.EstimatedTime);
        Console.WriteLine(duration.Format());
    }
    else if (battery is { Discharging: not 0, RemainingCapacity: > 0, Rate: < 0 })
    {
        // Rate is negative during discharging.
        var hours = battery.RemainingCapacity / Math.Abs((double)battery.Rate);
        var duration = TimeSpan.FromHours(hours);
        Console.WriteLine($"{duration.Format()} (calculated from discharge rate)");
    }
    else
    {
        Console.WriteLine("Unavailable");
    }

    Console.WriteLine(new string('-', 55));

    await Task.Delay(TimeSpan.FromSeconds(5));
}

internal static class Extensions
{
    internal static string Format(this TimeSpan duration)
    {
        var rounded = TimeSpan.FromMinutes(Math.Round(duration.TotalMinutes));
        var daysPart = rounded.Days > 0 ? $"{rounded.Days} d " : "";
        return $"{daysPart}{rounded.Hours} h {rounded.Minutes} min";
    }   
}

internal static partial class Interop
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemBatteryState
    {
        public byte AcOnLine;
        public byte BatteryPresent;
        public byte Charging;
        public byte Discharging;

        public byte Spare1;
        public byte Spare2;
        public byte Spare3;
        public byte Tag;

        public uint MaxCapacity;
        public uint RemainingCapacity;

        // Native documentation defines this as a signed LONG.
        public int Rate;

        public uint EstimatedTime;
        public uint DefaultAlert1;
        public uint DefaultAlert2;
    }

    [LibraryImport("PowrProf.dll")]
    internal static partial int CallNtPowerInformation(
        int InformationLevel,
        IntPtr InputBuffer,
        uint InputBufferLength,
        out SystemBatteryState OutputBuffer,
        uint OutputBufferLength);
}
