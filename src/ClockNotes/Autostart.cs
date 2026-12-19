using Microsoft.Win32;

namespace ClockNotes;

/// <summary>Autostart über den Run-Schlüssel des aktuellen Benutzers (keine Administratorrechte nötig).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ClockNotes";

    public static void Apply(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key is null)
        {
            return;
        }
        if (enabled && Environment.ProcessPath is { } exe)
        {
            // Bei jedem Start neu schreiben, damit ein verschobenes Programm weiter gefunden wird.
            key.SetValue(ValueName, "\"" + exe + "\"");
        }
        else if (key.GetValue(ValueName) != null)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
