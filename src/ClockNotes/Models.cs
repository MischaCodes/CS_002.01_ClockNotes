using System.ComponentModel;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace ClockNotes;

/// <summary>Wiederholung eines Termins.</summary>
public enum Recurrence
{
    None,
    Daily,
    Weekdays,
    Weekly,
    Monthly,
    Yearly,
}

/// <summary>Eine Termin-Notiz (Einzeiler mit Zeitpunkt).</summary>
public class Note
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime Time { get; set; }
    public string Text { get; set; } = "";

    /// <summary>Wurde quittiert (blinkt nicht mehr und wird nicht mehr angezeigt).</summary>
    public bool Done { get; set; }

    /// <summary>Stammt aus Outlook (Id = EntryId + Startzeit).</summary>
    public bool FromOutlook { get; set; }

    /// <summary>Wiederholung. Bei einer Serie ist <see cref="Time"/> immer der nächste Termin.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Recurrence Repeat { get; set; }

    /// <summary>Erster Termin der Serie; daraus werden Wochentag und Monatstag berechnet.</summary>
    public DateTime? Anchor { get; set; }

    /// <summary>Beginnt die Warnung? Die Warnzeit liegt <paramref name="leadMinutes"/> Minuten vor dem Termin.</summary>
    public bool IsDue(DateTime now, int leadMinutes) => Time.AddMinutes(-Math.Max(0, leadMinutes)) <= now;

    /// <summary>Der nächste Termin der Serie nach <paramref name="after"/> (und nach dem aktuellen Termin).</summary>
    public DateTime NextOccurrence(DateTime after)
    {
        if (Time > after)
        {
            after = Time;
        }
        var a = Anchor ?? Time;
        var candidate = Time;
        for (var k = 1; k < 100_000; k++)
        {
            candidate = Repeat switch
            {
                Recurrence.Daily => a.AddDays(k),
                Recurrence.Weekly => a.AddDays(7 * k),
                Recurrence.Monthly => a.AddMonths(k),
                Recurrence.Yearly => a.AddYears(k),
                Recurrence.Weekdays => a.Date.AddDays(k).Add(a.TimeOfDay),
                _ => DateTime.MaxValue,
            };
            var workday = candidate.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
            if (candidate > after && (Repeat != Recurrence.Weekdays || workday))
            {
                return candidate;
            }
        }
        return candidate;
    }

    /// <summary>Kurzbezeichnung für Anzeige und Hinweis.</summary>
    public string RepeatText => Repeat switch
    {
        Recurrence.Daily => "täglich",
        Recurrence.Weekdays => "werktags",
        Recurrence.Weekly => "wöchentlich",
        Recurrence.Monthly => "monatlich",
        Recurrence.Yearly => "jährlich",
        _ => "",
    };
}

/// <summary>Einstellungen; liegen als settings.json im Datenordner.</summary>
public class Settings
{
    /// <summary>0 = Digital, 1 = Digital groß mit Datum, 2 = Analog klassisch, 3 = Analog schlicht.</summary>
    public int ClockStyle { get; set; } = 0;

    /// <summary>Fenster liegt immer über allen anderen Fenstern.</summary>
    public bool AlwaysOnTop { get; set; } = true;

    public bool ShowSeconds { get; set; } = true;

    /// <summary>Beim Anmelden an Windows automatisch starten.</summary>
    public bool Autostart { get; set; }

    /// <summary>Symbol im Infobereich der Taskleiste (Tray) anzeigen.</summary>
    public bool ShowTrayIcon { get; set; } = true;

    /// <summary>Fenster ist sichtbar. Ausgeblendet wird es über das Tray-Symbol und kommt bei Alarm zurück.</summary>
    public bool WindowVisible { get; set; } = true;

    /// <summary>Position; ohne Wert sitzt das Fenster rechts oben.</summary>
    public double? Left { get; set; }
    public double? Top { get; set; }

    /// <summary>Bei Alarm einen Systemton abspielen.</summary>
    public bool PlaySound { get; set; } = true;

    public bool OutlookEnabled { get; set; }

    /// <summary>0 = klassisches Outlook (COM), 1 = neues Outlook / Microsoft 365 (Microsoft Graph).</summary>
    public int OutlookMode { get; set; }

    /// <summary>Anwendungs-ID (Client-ID) der eigenen App-Registrierung für Microsoft Graph.</summary>
    public string GraphClientId { get; set; } = "";

    /// <summary>Mandant: "common" (Standard), "organizations", "consumers" oder eine Mandanten-ID.</summary>
    public string GraphTenant { get; set; } = "common";

    /// <summary>Wie viele Tage im Voraus Termine aus Outlook geholt werden.</summary>
    public int OutlookDays { get; set; } = 2;

    /// <summary>Wie viele Minuten vor dem Termin die Warnung (Blinken, Ton) beginnt. 0 = genau zur Terminzeit.</summary>
    public int AlarmLeadMinutes { get; set; } = 2;
}

/// <summary>Anzeige-Hülle um eine Notiz mit Alarm- und Blinkzustand.</summary>
public sealed class NoteView : INotifyPropertyChanged
{
    private static readonly Brush Transparent = Brushes.Transparent;
    private static readonly Brush Hot = new SolidColorBrush(Color.FromArgb(0xDD, 0xD3, 0x2F, 0x2F));
    private static readonly Brush Warm = new SolidColorBrush(Color.FromArgb(0x66, 0xD3, 0x2F, 0x2F));

    private bool _isAlarm;
    private bool _blink;

    static NoteView()
    {
        Hot.Freeze();
        Warm.Freeze();
    }

    public NoteView(Note note) => Note = note;

    public Note Note { get; }

    public string TimeText
    {
        get
        {
            var day = Note.Time.Date;
            var prefix = day == DateTime.Today ? "" :
                day == DateTime.Today.AddDays(1) ? "morgen " : $"{Note.Time:dd.MM.} ";
            return prefix + Note.Time.ToString("HH:mm");
        }
    }

    public string Text => Note.Repeat == Recurrence.None ? Note.Text : "↻ " + Note.Text;

    public string Hint => Note.FromOutlook ? "Outlook – Klick quittiert"
        : Note.Repeat == Recurrence.None ? "Klick quittiert"
        : $"Serie ({Note.RepeatText}) – Klick quittiert, danach folgt der nächste Termin. Löschen entfernt die ganze Serie.";

    public bool IsAlarm
    {
        get => _isAlarm;
        set
        {
            if (_isAlarm == value)
            {
                return;
            }
            _isAlarm = value;
            Raise(nameof(IsAlarm));
            Raise(nameof(RowBrush));
        }
    }

    public bool Blink
    {
        get => _blink;
        set
        {
            if (_blink == value)
            {
                return;
            }
            _blink = value;
            Raise(nameof(RowBrush));
        }
    }

    public Brush RowBrush => !_isAlarm ? Transparent : _blink ? Hot : Warm;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Liest eine Eingabe der Form „[Serie] [TT.MM.[JJJJ]] HH:mm Text“.
/// Serie: täglich, werktags, wöchentlich, monatlich, jährlich oder ein Wochentag im Plural
/// (montags … sonntags, wöchentlich am jeweiligen Tag).
/// </summary>
public static partial class NoteParser
{
    [GeneratedRegex(@"^\s*(?:(täglich|werktags|wöchentlich|monatlich|jährlich|montags|dienstags|mittwochs|donnerstags|freitags|samstags|sonntags)\s+)?(?:(\d{1,2})\.(\d{1,2})\.(?:(\d{2,4}))?\s+)?(\d{1,2}):(\d{2})\s+(.+?)\s*$",
        RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    private static readonly Dictionary<string, DayOfWeek> Days = new(StringComparer.OrdinalIgnoreCase)
    {
        ["montags"] = DayOfWeek.Monday, ["dienstags"] = DayOfWeek.Tuesday, ["mittwochs"] = DayOfWeek.Wednesday,
        ["donnerstags"] = DayOfWeek.Thursday, ["freitags"] = DayOfWeek.Friday,
        ["samstags"] = DayOfWeek.Saturday, ["sonntags"] = DayOfWeek.Sunday,
    };

    /// <summary>Formatiert eine Notiz in der Eingabeform, damit sie sich unverändert bearbeiten lässt.</summary>
    public static string Format(Note note)
    {
        var word = note.Repeat switch
        {
            Recurrence.Daily => "täglich ",
            Recurrence.Weekdays => "werktags ",
            Recurrence.Weekly => "wöchentlich ",
            Recurrence.Monthly => "monatlich ",
            Recurrence.Yearly => "jährlich ",
            _ => "",
        };
        return $"{word}{note.Time:dd.MM.yyyy HH:mm} {note.Text}";
    }

    public static Note? Parse(string input, DateTime now)
    {
        var m = Pattern().Match(input);
        if (!m.Success)
        {
            return null;
        }
        try
        {
            var hour = int.Parse(m.Groups[5].Value);
            var minute = int.Parse(m.Groups[6].Value);
            if (hour > 23 || minute > 59)
            {
                return null;
            }
            var word = m.Groups[1].Success ? m.Groups[1].Value.ToLowerInvariant() : "";
            var hasDate = m.Groups[2].Success;

            DateTime time;
            if (hasDate)
            {
                var year = now.Year;
                if (m.Groups[4].Success)
                {
                    year = int.Parse(m.Groups[4].Value);
                    if (year < 100)
                    {
                        year += 2000;
                    }
                }
                time = new DateTime(year, int.Parse(m.Groups[3].Value), int.Parse(m.Groups[2].Value), hour, minute, 0);
                if (!m.Groups[4].Success && time < now.Date)
                {
                    time = time.AddYears(1);
                }
            }
            else
            {
                time = now.Date.AddHours(hour).AddMinutes(minute);
                if (time <= now)
                {
                    time = time.AddDays(1);
                }
            }

            var repeat = word switch
            {
                "täglich" => Recurrence.Daily,
                "werktags" => Recurrence.Weekdays,
                "wöchentlich" or "montags" or "dienstags" or "mittwochs" or "donnerstags"
                    or "freitags" or "samstags" or "sonntags" => Recurrence.Weekly,
                "monatlich" => Recurrence.Monthly,
                "jährlich" => Recurrence.Yearly,
                _ => Recurrence.None,
            };

            if (!hasDate && Days.TryGetValue(word, out var day))
            {
                // Nächster passender Wochentag, heute nur wenn die Zeit noch aussteht.
                time = now.Date.AddHours(hour).AddMinutes(minute);
                while (time.DayOfWeek != day || time <= now)
                {
                    time = time.AddDays(1);
                }
            }
            else if (repeat == Recurrence.Weekdays)
            {
                while (time.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                {
                    time = time.AddDays(1);
                }
            }

            return new Note
            {
                Time = time, Text = m.Groups[7].Value, Repeat = repeat,
                Anchor = repeat == Recurrence.None ? null : time,
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
