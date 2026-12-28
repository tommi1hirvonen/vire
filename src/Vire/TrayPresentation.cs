namespace Vire;

internal enum TrayIconVariant
{
    Neutral,
    Charging,
    Full,
    Connected,
    Discharging
}

internal readonly record struct TrayPresentation(string Text, TrayIconVariant Icon);
