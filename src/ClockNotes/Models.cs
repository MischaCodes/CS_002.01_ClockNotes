// Datenmodell von ClockNotes: Notizen (Termine), Einstellungen, die Anzeige-Hülle für die Liste
// und der Parser, der aus einer getippten Zeile eine Notiz macht.
// Die Klassen Note und Settings werden als JSON gespeichert (siehe Storage).
using System.ComponentModel;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace ClockNotes;

/// <summary>Wiederholung eines Termins.</summary>
public enum Recurrence
{
    // Einmaliger Termin ohne Wiederholung.
    None,
    // Jeden Tag zur selben Uhrzeit.
    Daily,
    // Montag bis Freitag.
    Weekdays,
    // Jede Woche am selben Wochentag.
    Weekly,
    // Jeden Monat am selben Tag (kürzere Monate werden von DateTime.AddMonths angepasst).
    Monthly,
    // Jedes Jahr am selben Datum.
    Yearly,
}

/// <summary>Eine Termin-Notiz (Einzeiler mit Zeitpunkt).</summary>
public class Note
{
    /// <summary>Eindeutige Kennung; sie bleibt beim Bearbeiten gleich und erlaubt das Wiederfinden in der Liste.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Zeitpunkt des Termins (bei einer Serie: der nächste Termin).</summary>
    public DateTime Time { get; set; }
    /// <summary>Inhalt der Notiz, ein einzelner Text ohne Zeilenumbruch.</summary>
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
        // Es soll immer ein Termin NACH dem aktuellen herauskommen, nie derselbe oder ein früherer.
        if (Time > after)
        {
            after = Time;
        }
        // Die Berechnung geht immer vom ersten Termin der Serie aus (a) und zählt k Schritte weiter.
        // Das ist genauer als vom letzten Termin weiterzurechnen: Ein 31. würde sonst nach einem
        // kürzeren Monat dauerhaft auf den 28./30. rutschen.
        var a = Anchor ?? Time;
        var candidate = Time;
        // Schritt für Schritt vorwärts suchen, bis ein Termin in der Zukunft liegt.
        // Die Obergrenze verhindert eine Endlosschleife bei unerwarteten Daten.
        for (var k = 1; k < 100_000; k++)
        {
            // Kandidat k Schritte nach dem ersten Termin; bei Werktagen Tag für Tag, Wochenenden werden unten übersprungen.
            candidate = Repeat switch
            {
                Recurrence.Daily => a.AddDays(k),
                Recurrence.Weekly => a.AddDays(7 * k),
                Recurrence.Monthly => a.AddMonths(k),
                Recurrence.Yearly => a.AddYears(k),
                Recurrence.Weekdays => a.Date.AddDays(k).Add(a.TimeOfDay),
                _ => DateTime.MaxValue,
            };
            // Bei „werktags“ zählt ein Samstag oder Sonntag nicht als Termin.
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

    /// <summary>Sekunden in der Uhr anzeigen.</summary>
    public bool ShowSeconds { get; set; } = true;

    /// <summary>Beim Anmelden an Windows automatisch starten.</summary>
    public bool Autostart { get; set; }

    /// <summary>Symbol im Infobereich der Taskleiste (Tray) anzeigen.</summary>
    public bool ShowTrayIcon { get; set; } = true;

    /// <summary>Fenster ist sichtbar. Ausgeblendet wird es über das Tray-Symbol und kommt bei Alarm zurück.</summary>
    public bool WindowVisible { get; set; } = true;

    /// <summary>Position; ohne Wert sitzt das Fenster rechts oben.</summary>
    // Linke und obere Fensterposition in Bildschirmpunkten; null bedeutet „Standardposition“.
    public double? Left { get; set; }
    public double? Top { get; set; }

    /// <summary>Bei Alarm einen Systemton abspielen.</summary>
    public bool PlaySound { get; set; } = true;

    /// <summary>Termine aus Outlook übernehmen.</summary>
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
    // Hintergrundfarben der Zeile: normal durchsichtig, bei Alarm rot – abwechselnd stark (Hot) und schwach (Warm) für das Blinken.
    private static readonly Brush Transparent = Brushes.Transparent;
    private static readonly Brush Hot = new SolidColorBrush(Color.FromArgb(0xDD, 0xD3, 0x2F, 0x2F));
    private static readonly Brush Warm = new SolidColorBrush(Color.FromArgb(0x66, 0xD3, 0x2F, 0x2F));

    // Zustände, aus denen sich die Zeilenfarbe ergibt.
    private bool _isAlarm;
    private bool _blink;

    // Eingefrorene Pinsel sind unveränderlich und dürfen in WPF threadübergreifend und schneller verwendet werden.
    static NoteView()
    {
        Hot.Freeze();
        Warm.Freeze();
    }

    /// <summary>Verpackt eine Notiz für die Anzeige.</summary>
    public NoteView(Note note) => Note = note;

    /// <summary>Die zugrunde liegende Notiz.</summary>
    public Note Note { get; }

    /// <summary>Uhrzeit für die Liste; heutige Termine ohne Datum, morgige mit „morgen“, sonst mit Datum (ferne aus anderen Jahren mit Jahr).</summary>
    public string TimeText => FormatTime(Note.Time, DateTime.Today);

    /// <summary>Formatiert die Terminzeit bezogen auf den Tag <paramref name="today"/> (übergeben, damit testbar).</summary>
    public static string FormatTime(DateTime time, DateTime today)
    {
        var day = time.Date;
        // Das Jahr nur zeigen, wenn es ein anderes ist und der Tag mehr als 30 Tage entfernt liegt:
        // So bleibt Anfang Januar kurz, ein jährlicher Termin in zwölf Monaten sieht aber nicht wie heute aus.
        var showYear = day.Year != today.Year && Math.Abs((day - today.Date).Days) > 30;
        // Datumsvorsatz: heute = nichts, morgen = „morgen “, sonst „TT.MM. “ bzw. „TT.MM.JJ “.
        var prefix = day == today.Date ? "" :
            day == today.Date.AddDays(1) ? "morgen " :
            showYear ? $"{time:dd.MM.yy} " : $"{time:dd.MM.} ";
        return prefix + time.ToString("HH:mm");
    }

    /// <summary>
    /// Nach einem Tageswechsel aufrufen: <see cref="TimeText"/> hängt vom heutigen Datum ab,
    /// die Oberfläche liest ihn aber nur auf Meldung neu.
    /// </summary>
    public void RefreshTimeText() => Raise(nameof(TimeText));

    /// <summary>Text für die Liste; Serientermine erhalten das Symbol ↻.</summary>
    public string Text => Note.Repeat == Recurrence.None ? Note.Text : "↻ " + Note.Text;

    /// <summary>Hinweistext (Tooltip), der erklärt, was ein Klick auf die Zeile bewirkt.</summary>
    public string Hint => Note.FromOutlook ? "Outlook – Klick quittiert"
        : Note.Repeat == Recurrence.None ? "Klick quittiert"
        : $"Serie ({Note.RepeatText}) – Klick quittiert, danach folgt der nächste Termin. Löschen entfernt die ganze Serie.";

    /// <summary>Wahr, solange die Warnzeit des Termins läuft; färbt die Zeile rot.</summary>
    public bool IsAlarm
    {
        get => _isAlarm;
        set
        {
            // Nur bei echter Änderung melden, sonst würde die Liste unnötig neu gezeichnet.
            if (_isAlarm == value)
            {
                return;
            }
            _isAlarm = value;
            Raise(nameof(IsAlarm));
            Raise(nameof(RowBrush));
        }
    }

    /// <summary>Taktgeber für das Blinken: wechselt periodisch zwischen stark und schwach rot.</summary>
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

    /// <summary>Aktuelle Hintergrundfarbe der Zeile (durchsichtig, schwach rot oder stark rot).</summary>
    public Brush RowBrush => !_isAlarm ? Transparent : _blink ? Hot : Warm;

    /// <summary>Meldet der Oberfläche, dass sich eine Eigenschaft geändert hat.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Löst PropertyChanged für die angegebene Eigenschaft aus.</summary>
    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Liest eine Eingabe der Form „[Serie] [TT.MM.[JJJJ]] HH:mm Text“.
/// Serie: täglich, werktags, wöchentlich, monatlich, jährlich oder ein Wochentag im Plural
/// (montags … sonntags, wöchentlich am jeweiligen Tag).
/// </summary>
public static partial class NoteParser
{
    // Aufbau der Eingabe, Gruppen in dieser Reihenfolge:
    //   1 Serienwort (optional)   2 Tag  3 Monat  4 Jahr (optional)   5 Stunde  6 Minute   7 Text
    // Der Compiler erzeugt den Regex-Code zur Übersetzungszeit (GeneratedRegex), das ist schneller als zur Laufzeit.
    [GeneratedRegex(@"^\s*(?:(täglich|werktags|wöchentlich|monatlich|jährlich|montags|dienstags|mittwochs|donnerstags|freitags|samstags|sonntags)\s+)?(?:(\d{1,2})\.(\d{1,2})\.(?:(\d{2,4}))?\s+)?(\d{1,2}):(\d{2})\s+(.+?)\s*$",
        RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    // Zuordnung der Wochentagswörter („montags“ …) zu den Wochentagen; Groß-/Kleinschreibung egal.
    private static readonly Dictionary<string, DayOfWeek> Days = new(StringComparer.OrdinalIgnoreCase)
    {
        ["montags"] = DayOfWeek.Monday, ["dienstags"] = DayOfWeek.Tuesday, ["mittwochs"] = DayOfWeek.Wednesday,
        ["donnerstags"] = DayOfWeek.Thursday, ["freitags"] = DayOfWeek.Friday,
        ["samstags"] = DayOfWeek.Saturday, ["sonntags"] = DayOfWeek.Sunday,
    };

    // Serienwort und Datum am Zeilenanfang (Gruppe 1 = Serienwort samt Leerraum, Gruppe 2 = Datum, Gruppe 3 = Rest).
    [GeneratedRegex(@"^(\s*(?:(?:täglich|werktags|wöchentlich|monatlich|jährlich|montags|dienstags|mittwochs|donnerstags|freitags|samstags|sonntags)\s+)?)(\d{1,2}\.\d{1,2}\.(?:\d{2,4})?\s+)?(.*)$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex DatePrefix();

    /// <summary>Setzt oder ersetzt das Datum in einer Eingabezeile (für die Kalenderauswahl); Serienwort, Uhrzeit und Text bleiben.</summary>
    public static string WithDate(string input, DateTime date)
    {
        var m = DatePrefix().Match(input);
        return $"{m.Groups[1].Value}{date:dd.MM.yyyy} {m.Groups[3].Value}";
    }

    /// <summary>Liest das Datum aus einer Eingabezeile, falls dort ein volles Datum „TT.MM.JJJJ“ steht.</summary>
    public static DateTime? DateOf(string input)
    {
        var m = DatePrefix().Match(input);
        return m.Groups[2].Success
            && DateTime.TryParseExact(m.Groups[2].Value.Trim(), "d.M.yyyy", null, System.Globalization.DateTimeStyles.None, out var d)
            ? d : null;
    }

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

    /// <summary>
    /// Wandelt eine Eingabe in eine Notiz um.
    /// </summary>
    /// <param name="input">Die getippte Zeile.</param>
    /// <param name="now">Aktuelle Zeit; wird übergeben, damit sich die Methode testen lässt.</param>
    /// <returns>Die Notiz oder null, wenn die Eingabe nicht verstanden wurde.</returns>
    public static Note? Parse(string input, DateTime now)
    {
        // Eingabe gegen das Muster prüfen; passt sie nicht, ist sie ungültig.
        var m = Pattern().Match(input);
        if (!m.Success)
        {
            return null;
        }
        try
        {
            // Uhrzeit prüfen: Das Muster erlaubt auch 99:99, deshalb hier die echten Grenzen.
            var hour = int.Parse(m.Groups[5].Value);
            var minute = int.Parse(m.Groups[6].Value);
            if (hour > 23 || minute > 59)
            {
                return null;
            }
            // Serienwort (kleingeschrieben) und Angabe, ob ein Datum mitgegeben wurde.
            var word = m.Groups[1].Success ? m.Groups[1].Value.ToLowerInvariant() : "";
            var hasDate = m.Groups[2].Success;

            // Zeitpunkt bestimmen: mit Datum (Jahr optional) oder nur mit Uhrzeit (dann heute bzw. morgen).
            DateTime time;
            if (hasDate)
            {
                // Ohne Jahresangabe gilt das laufende Jahr; zweistellige Jahre bedeuten 20xx.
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
                // Datum ohne Jahr, das schon vorbei ist, meint das nächste Jahr.
                if (!m.Groups[4].Success && time < now.Date)
                {
                    time = time.AddYears(1);
                }
            }
            else
            {
                // Nur Uhrzeit: heute, falls sie noch aussteht, sonst morgen.
                time = now.Date.AddHours(hour).AddMinutes(minute);
                if (time <= now)
                {
                    time = time.AddDays(1);
                }
            }

            // Serienwort in die Wiederholungsart übersetzen; Wochentagswörter bedeuten „wöchentlich“.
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
            // Bei „werktags“ nicht auf einem Wochenende beginnen.
            else if (repeat == Recurrence.Weekdays)
            {
                while (time.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                {
                    time = time.AddDays(1);
                }
            }

            // Bei Serien merkt sich Anchor den ersten Termin (siehe NextOccurrence).
            return new Note
            {
                Time = time, Text = m.Groups[7].Value, Repeat = repeat,
                Anchor = repeat == Recurrence.None ? null : time,
            };
        }
        // Ungültiges Datum (z. B. 31.02.): wie eine falsche Eingabe behandeln.
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
