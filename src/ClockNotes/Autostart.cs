using Microsoft.Win32;

namespace ClockNotes;

/// <summary>Autostart über den Run-Schlüssel des aktuellen Benutzers (keine Administratorrechte nötig).</summary>
public static class Autostart
{
    /// <summary>Registry-Pfad unter HKEY_CURRENT_USER; Programme darin starten bei der Anmeldung des Benutzers.</summary>
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    /// <summary>Name des Eintrags im Run-Schlüssel.</summary>
    private const string ValueName = "ClockNotes";

    /// <summary>Trägt das Programm in den Autostart ein oder entfernt es.</summary>
    /// <param name="enabled">Wahr: Eintrag setzen; falsch: Eintrag entfernen.</param>
    public static void Apply(bool enabled)
    {
        // Schlüssel zum Schreiben öffnen; ohne Zugriff (null) gibt es nichts zu tun.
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
        // Autostart aus: vorhandenen Eintrag entfernen (nichts tun, wenn keiner da ist).
        else if (key.GetValue(ValueName) != null)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
