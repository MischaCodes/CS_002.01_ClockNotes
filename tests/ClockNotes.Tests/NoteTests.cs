// Automatische Tests (xUnit) für die Logik hinter den Terminen: Eingabe lesen (NoteParser), Serientermine berechnen
// (Recurrence) und Vorwarnzeit (Alarm). Jeder Test prüft genau ein Verhalten; die Namen beschreiben es.
// Alle Tests verwenden eine feste „Jetzt“-Zeit, damit sie unabhängig vom echten Datum immer gleich laufen.
using ClockNotes;
using Xunit;

namespace ClockNotes.Tests;

/// <summary>Tests für das Einlesen der Eingabe „[Serie] [TT.MM.[JJJJ]] HH:mm Text“.</summary>
public class NoteParserTests
{
    // Feste Bezugszeit für alle Parser-Tests.
    // Mittwoch, 16.12.2026 10:00
    private static readonly DateTime Now = new(2026, 12, 16, 10, 0, 0);

    [Fact]
    // Nur Uhrzeit: Liegt sie noch vor uns, gilt der heutige Tag.
    public void EinfacheUhrzeit_HeuteWennNochOffen()
    {
        var n = NoteParser.Parse("14:30 Zahnarzt", Now)!;
        Assert.Equal(new DateTime(2026, 12, 16, 14, 30, 0), n.Time);
        Assert.Equal("Zahnarzt", n.Text);
        Assert.Equal(Recurrence.None, n.Repeat);
    }

    [Fact]
    // Nur Uhrzeit, die heute schon vorbei ist: Der Termin rutscht auf morgen.
    public void Uhrzeit_SchonVorbei_MorgenAbweichung()
    {
        Assert.Equal(new DateTime(2026, 12, 17, 9, 0, 0), NoteParser.Parse("09:00 Früh", Now)!.Time);
    }

    [Fact]
    // Datum ohne Jahr, das noch aussteht: laufendes Jahr.
    public void MitDatum_OhneJahr()
    {
        Assert.Equal(new DateTime(2026, 12, 24, 18, 0, 0), NoteParser.Parse("24.12. 18:00 Bescherung", Now)!.Time);
    }

    [Fact]
    // Datum ohne Jahr, das schon vorbei ist: nächstes Jahr.
    public void MitDatum_Vergangen_NaechstesJahr()
    {
        Assert.Equal(new DateTime(2027, 3, 1, 8, 0, 0), NoteParser.Parse("01.03. 08:00 Frühling", Now)!.Time);
    }

    [Fact]
    // „montags“ bedeutet wöchentlich und beginnt am nächsten Montag.
    public void Wochentag_NaechsterPassender()
    {
        var n = NoteParser.Parse("montags 09:00 Teamrunde", Now)!;
        Assert.Equal(Recurrence.Weekly, n.Repeat);
        Assert.Equal(new DateTime(2026, 12, 21, 9, 0, 0), n.Time);
    }

    [Fact]
    // Beginnt „werktags“ an einem Samstag, wird der erste Termin auf den Montag verschoben.
    public void Werktags_Wochenende_RuecktAufMontag()
    {
        var samstag = new DateTime(2026, 12, 19, 10, 0, 0);
        var n = NoteParser.Parse("werktags 08:30 Standup", samstag)!;
        Assert.Equal(new DateTime(2026, 12, 21, 8, 30, 0), n.Time);
    }

    [Theory]
    [InlineData("14:30 Zahnarzt")]
    [InlineData("werktags 08:30 Standup")]
    [InlineData("monatlich 01.01.2027 09:00 Miete")]
    // Runde hin und zurück: Was Format ausgibt, muss Parse wieder genauso lesen (wichtig für „Bearbeiten“).
    public void Format_ErgibtWiederEinlesbareEingabe(string input)
    {
        var original = NoteParser.Parse(input, Now)!;
        var again = NoteParser.Parse(NoteParser.Format(original), Now)!;
        Assert.Equal(original.Time, again.Time);
        Assert.Equal(original.Text, again.Text);
        Assert.Equal(original.Repeat, again.Repeat);
    }

    [Fact]
    // Unverständliche Eingaben und unmögliche Uhrzeiten (25:99) ergeben null statt einer falschen Notiz.
    public void Ungueltig_Null()
    {
        Assert.Null(NoteParser.Parse("kein Termin", Now));
        Assert.Null(NoteParser.Parse("25:99 Unsinn", Now));
    }

    [Theory]
    // Kalenderauswahl: Datum wird eingefügt oder ersetzt, Serienwort/Uhrzeit/Text bleiben.
    [InlineData("14:30 Zahnarzt", "24.12.2026 14:30 Zahnarzt")]
    [InlineData("01.03. 08:00 Frühling", "24.12.2026 08:00 Frühling")]
    [InlineData("werktags 08:30 Standup", "werktags 24.12.2026 08:30 Standup")]
    [InlineData("", "24.12.2026 ")]
    public void WithDate_setzt_das_Datum(string input, string expected)
    {
        var result = NoteParser.WithDate(input, new DateTime(2026, 12, 24));
        Assert.Equal(expected, result);
    }

    [Fact]
    // Eingabe mit gesetztem Datum muss sich wieder als Termin lesen lassen.
    public void WithDate_Ergebnis_ist_parsbar()
    {
        var n = NoteParser.Parse(NoteParser.WithDate("14:30 Zahnarzt", new DateTime(2027, 2, 3)), Now)!;
        Assert.Equal(new DateTime(2027, 2, 3, 14, 30, 0), n.Time);
        Assert.Equal(new DateTime(2027, 2, 3), NoteParser.DateOf("03.02.2027 14:30 x"));
        Assert.Null(NoteParser.DateOf("14:30 x"));
    }
}

/// <summary>Tests für die Berechnung des nächsten Termins einer Serie.</summary>
public class RecurrenceTests
{
    // Hilfsmethode: Serie, die an einem bestimmten Zeitpunkt beginnt.
    private static Note Make(Recurrence r, DateTime t) => new() { Time = t, Anchor = t, Repeat = r, Text = "x" };

    [Fact]
    // Täglich: nächster Tag, gleiche Uhrzeit.
    public void Taeglich() =>
        Assert.Equal(new DateTime(2026, 12, 17, 8, 0, 0),
            Make(Recurrence.Daily, new DateTime(2026, 12, 16, 8, 0, 0)).NextOccurrence(new DateTime(2026, 12, 16, 8, 1, 0)));

    [Fact]
    // Lag die Serie lange brach, springt der nächste Termin direkt in die Zukunft statt Tag für Tag nachzuholen.
    public void Taeglich_UebersprungeneTage()
    {
        var n = Make(Recurrence.Daily, new DateTime(2026, 12, 1, 8, 0, 0));
        Assert.Equal(new DateTime(2026, 12, 17, 8, 0, 0), n.NextOccurrence(new DateTime(2026, 12, 16, 12, 0, 0)));
    }

    [Fact]
    // Freitag → nächster Termin ist Montag (Samstag und Sonntag zählen nicht).
    public void Werktags_UeberschreitetWochenende() =>
        Assert.Equal(new DateTime(2026, 12, 21, 8, 0, 0), // Montag
            Make(Recurrence.Weekdays, new DateTime(2026, 12, 18, 8, 0, 0)).NextOccurrence(new DateTime(2026, 12, 18, 8, 5, 0)));

    [Fact]
    // Wöchentlich: genau sieben Tage später.
    public void Woechentlich() =>
        Assert.Equal(new DateTime(2026, 12, 28, 9, 0, 0),
            Make(Recurrence.Weekly, new DateTime(2026, 12, 21, 9, 0, 0)).NextOccurrence(new DateTime(2026, 12, 21, 9, 1, 0)));

    [Fact]
    // Ein Termin am 31. fällt im Februar auf den 28.; im März muss er wieder der 31. sein, nicht der 28.
    public void Monatlich_Tag31_BleibtAmMonatsende()
    {
        var n = Make(Recurrence.Monthly, new DateTime(2026, 1, 31, 10, 0, 0));
        n.Time = new DateTime(2026, 2, 28, 10, 0, 0); // aktueller Termin im Februar (geklemmt)
        Assert.Equal(new DateTime(2026, 3, 31, 10, 0, 0), n.NextOccurrence(new DateTime(2026, 2, 28, 10, 1, 0)));
    }

    [Fact]
    // Jährlich: gleiches Datum im Folgejahr.
    public void Jaehrlich() =>
        Assert.Equal(new DateTime(2027, 12, 24, 18, 0, 0),
            Make(Recurrence.Yearly, new DateTime(2026, 12, 24, 18, 0, 0)).NextOccurrence(new DateTime(2026, 12, 24, 18, 1, 0)));
}

/// <summary>Tests für den Beginn der Warnung vor einem Termin.</summary>
public class AlarmTests
{
    // Fester Termin, auf den sich die Tests beziehen.
    private static readonly DateTime Termin = new(2026, 12, 16, 14, 0, 0);

    [Theory]
    [InlineData(0, 13, 59, false)]
    [InlineData(0, 14, 0, true)]
    [InlineData(10, 13, 49, false)]
    [InlineData(10, 13, 50, true)]
    [InlineData(10, 14, 5, true)]
    [InlineData(-5, 13, 59, false)] // negative Werte zählen wie 0
    // Parameter: Vorwarnzeit in Minuten, Uhrzeit (Stunde, Minute) und ob die Warnung dann beginnen soll.
    public void Warnung_beginnt_zur_Vorwarnzeit(int lead, int hour, int minute, bool expected)
    {
        var note = new Note { Time = Termin };
        Assert.Equal(expected, note.IsDue(new DateTime(2026, 12, 16, hour, minute, 0), lead));
    }
}

/// <summary>Tests für die Zeitangabe in der Terminliste.</summary>
public class TimeTextTests
{
    [Theory]
    // Derselbe Termin (17.12. 09:00), an verschiedenen Tagen betrachtet.
    [InlineData(15, "17.12. 09:00")]
    [InlineData(16, "morgen 09:00")]
    [InlineData(17, "09:00")]
    [InlineData(18, "17.12. 09:00")]
    public void Vorsatz_HaengtVomHeutigenTagAb(int heute, string erwartet)
    {
        Assert.Equal(erwartet, NoteView.FormatTime(new DateTime(2026, 12, 17, 9, 0, 0), new DateTime(2026, 12, heute)));
    }

    [Theory]
    // Jahreswechsel: Termin am Tag (Jahr, Monat, Tag), betrachtet am Tag „heute“, jeweils 09:00.
    [InlineData("2027-01-01", "2026-12-31", "morgen 09:00")]
    [InlineData("2027-01-01", "2027-01-01", "09:00")]
    [InlineData("2027-01-05", "2026-12-21", "05.01. 09:00")]
    [InlineData("2026-12-28", "2027-01-02", "28.12. 09:00")]
    [InlineData("2027-12-21", "2026-12-21", "21.12.27 09:00")]
    [InlineData("2026-03-01", "2027-01-02", "01.03.26 09:00")]
    public void Jahreswechsel(string termin, string heute, string erwartet)
    {
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        var time = DateTime.Parse(termin, invariant).AddHours(9);
        Assert.Equal(erwartet, NoteView.FormatTime(time, DateTime.Parse(heute, invariant)));
    }
}
