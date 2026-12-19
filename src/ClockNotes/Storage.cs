using System.IO;
using System.Text.Json;

namespace ClockNotes;

/// <summary>Speichert Notizen und Einstellungen als JSON im Datenordner (MWG_DATASPACE).</summary>
public static class Storage
{
    private const string ProjectName = "CS_002.02_ClockNotes";
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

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

    private static string NotesFile => Path.Combine(DataDir, "notes.json");
    private static string SettingsFile => Path.Combine(DataDir, "settings.json");

    public static List<Note> LoadNotes() => Read(NotesFile, new List<Note>());

    public static void SaveNotes(List<Note> notes) => Write(NotesFile, notes);

    public static Settings LoadSettings() => Read(SettingsFile, new Settings());

    public static void SaveSettings(Settings settings) => Write(SettingsFile, settings);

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

    private static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(DataDir);
        File.WriteAllText(path, JsonSerializer.Serialize(value, Options));
    }
}
