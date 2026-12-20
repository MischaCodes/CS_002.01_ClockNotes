using System.IO;
using System.Text.Json;

namespace ClockNotes;

/// <summary>Speichert Notizen und Einstellungen als JSON im Datenordner (MWG_DATASPACE).</summary>
public static class Storage
{
    /// <summary>Name des Projektordners im Datenbereich. Daten liegen getrennt vom Programm, damit eine Neuinstallation sie nicht löscht.</summary>
    private const string ProjectName = "CS_002.02_ClockNotes";
    /// <summary>JSON-Einstellungen: eingerückt, damit die Dateien von Hand lesbar und prüfbar bleiben.</summary>
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>
    /// Datenordner: %MWG_DATASPACE%\CS_002.02_ClockNotes. Ist die Umgebungsvariable nicht gesetzt, gilt D:\Dataspace.
    /// </summary>
    public static string DataDir
    {
        get
        {
            var root = Environment.GetEnvironmentVariable("MWG_DATASPACE");
            if (string.IsNullOrWhiteSpace(root))
            {
                root = @"D:\Dataspace";
            }
            return Path.Combine(root, ProjectName);
        }
    }

    /// <summary>Datei mit allen Notizen.</summary>
    private static string NotesFile => Path.Combine(DataDir, "notes.json");
    /// <summary>Datei mit den Einstellungen.</summary>
    private static string SettingsFile => Path.Combine(DataDir, "settings.json");

    /// <summary>Lädt alle Notizen; fehlt die Datei, ist die Liste leer.</summary>
    public static List<Note> LoadNotes() => Read(NotesFile, new List<Note>());

    /// <summary>Speichert alle Notizen (überschreibt die Datei).</summary>
    public static void SaveNotes(List<Note> notes) => Write(NotesFile, notes);

    /// <summary>Lädt die Einstellungen; fehlt die Datei, gelten die Standardwerte.</summary>
    public static Settings LoadSettings() => Read(SettingsFile, new Settings());

    /// <summary>Speichert die Einstellungen (überschreibt die Datei).</summary>
    public static void SaveSettings(Settings settings) => Write(SettingsFile, settings);

    /// <summary>
    /// Liest eine JSON-Datei. Fehlt sie oder ist sie defekt, wird der Ersatzwert geliefert,
    /// damit das Programm trotzdem startet.
    /// </summary>
    private static T Read<T>(string path, T fallback)
    {
        if (!File.Exists(path))
        {
            return fallback;
        }
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? fallback;
        }
        catch (JsonException)
        {
            // Defekte Datei nicht überschreiben, sondern sichern.
            File.Copy(path, path + ".defekt", overwrite: true);
            return fallback;
        }
    }

    /// <summary>Schreibt einen Wert als JSON und legt den Datenordner bei Bedarf an.</summary>
    private static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(DataDir);
        File.WriteAllText(path, JsonSerializer.Serialize(value, Options));
    }
}
