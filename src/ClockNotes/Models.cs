using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace ClockNotes;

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

    /// <summary>Wie viele Minuten vor Beginn ein Outlook-Termin blinkt.</summary>
    public int OutlookLeadMinutes { get; set; } = 5;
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

    public string Text => Note.Text;

    public string Hint => Note.FromOutlook ? "Outlook – Klick quittiert" : "Klick quittiert";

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

/// <summary>Liest eine Eingabe der Form „[TT.MM.[JJJJ]] HH:mm Text“.</summary>
public static partial class NoteParser
{
    [GeneratedRegex(@"^\s*(?:(\d{1,2})\.(\d{1,2})\.(?:(\d{2,4}))?\s+)?(\d{1,2}):(\d{2})\s+(.+?)\s*$")]
    private static partial Regex Pattern();

    public static Note? Parse(string input, DateTime now)
    {
        var m = Pattern().Match(input);
        if (!m.Success)
        {
            return null;
        }
        try
        {
            var hour = int.Parse(m.Groups[4].Value);
            var minute = int.Parse(m.Groups[5].Value);
            DateTime time;
            if (m.Groups[1].Success)
            {
                var year = now.Year;
                if (m.Groups[3].Success)
                {
                    year = int.Parse(m.Groups[3].Value);
                    if (year < 100)
                    {
                        year += 2000;
                    }
                }
                time = new DateTime(year, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value), hour, minute, 0);
                if (!m.Groups[3].Success && time < now.Date)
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
            return new Note { Time = time, Text = m.Groups[6].Value };
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
