using ClockNotes;
using Xunit;

namespace ClockNotes.Tests;

public class NoteParserTests
{
    // Mittwoch, 16.12.2026 10:00
    private static readonly DateTime Now = new(2026, 12, 16, 10, 0, 0);

    [Fact]
    public void EinfacheUhrzeit_HeuteWennNochOffen()
    {
        var n = NoteParser.Parse("14:30 Zahnarzt", Now)!;
        Assert.Equal(new DateTime(2026, 12, 16, 14, 30, 0), n.Time);
        Assert.Equal("Zahnarzt", n.Text);
        Assert.Equal(Recurrence.None, n.Repeat);
    }

    [Fact]
    public void Uhrzeit_SchonVorbei_MorgenAbweichung()
    {
        Assert.Equal(new DateTime(2026, 12, 17, 9, 0, 0), NoteParser.Parse("09:00 Früh", Now)!.Time);
    }

    [Fact]
    public void MitDatum_OhneJahr()
    {
        Assert.Equal(new DateTime(2026, 12, 24, 18, 0, 0), NoteParser.Parse("24.12. 18:00 Bescherung", Now)!.Time);
    }

    [Fact]
    public void MitDatum_Vergangen_NaechstesJahr()
    {
        Assert.Equal(new DateTime(2027, 3, 1, 8, 0, 0), NoteParser.Parse("01.03. 08:00 Frühling", Now)!.Time);
    }

    [Fact]
    public void Wochentag_NaechsterPassender()
    {
        var n = NoteParser.Parse("montags 09:00 Teamrunde", Now)!;
        Assert.Equal(Recurrence.Weekly, n.Repeat);
        Assert.Equal(new DateTime(2026, 12, 21, 9, 0, 0), n.Time);
    }

    [Fact]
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
    public void Format_ErgibtWiederEinlesbareEingabe(string input)
    {
        var original = NoteParser.Parse(input, Now)!;
        var again = NoteParser.Parse(NoteParser.Format(original), Now)!;
        Assert.Equal(original.Time, again.Time);
        Assert.Equal(original.Text, again.Text);
        Assert.Equal(original.Repeat, again.Repeat);
    }

    [Fact]
    public void Ungueltig_Null()
    {
        Assert.Null(NoteParser.Parse("kein Termin", Now));
        Assert.Null(NoteParser.Parse("25:99 Unsinn", Now));
    }
}

public class RecurrenceTests
{
    private static Note Make(Recurrence r, DateTime t) => new() { Time = t, Anchor = t, Repeat = r, Text = "x" };

    [Fact]
    public void Taeglich() =>
        Assert.Equal(new DateTime(2026, 12, 17, 8, 0, 0),
            Make(Recurrence.Daily, new DateTime(2026, 12, 16, 8, 0, 0)).NextOccurrence(new DateTime(2026, 12, 16, 8, 1, 0)));

    [Fact]
    public void Taeglich_UebersprungeneTage()
    {
        var n = Make(Recurrence.Daily, new DateTime(2026, 12, 1, 8, 0, 0));
        Assert.Equal(new DateTime(2026, 12, 17, 8, 0, 0), n.NextOccurrence(new DateTime(2026, 12, 16, 12, 0, 0)));
    }

    [Fact]
    public void Werktags_UeberschreitetWochenende() =>
        Assert.Equal(new DateTime(2026, 12, 21, 8, 0, 0), // Montag
            Make(Recurrence.Weekdays, new DateTime(2026, 12, 18, 8, 0, 0)).NextOccurrence(new DateTime(2026, 12, 18, 8, 5, 0)));

    [Fact]
    public void Woechentlich() =>
        Assert.Equal(new DateTime(2026, 12, 28, 9, 0, 0),
            Make(Recurrence.Weekly, new DateTime(2026, 12, 21, 9, 0, 0)).NextOccurrence(new DateTime(2026, 12, 21, 9, 1, 0)));

    [Fact]
    public void Monatlich_Tag31_BleibtAmMonatsende()
    {
        var n = Make(Recurrence.Monthly, new DateTime(2026, 1, 31, 10, 0, 0));
        n.Time = new DateTime(2026, 2, 28, 10, 0, 0); // aktueller Termin im Februar (geklemmt)
        Assert.Equal(new DateTime(2026, 3, 31, 10, 0, 0), n.NextOccurrence(new DateTime(2026, 2, 28, 10, 1, 0)));
    }

    [Fact]
    public void Jaehrlich() =>
        Assert.Equal(new DateTime(2027, 12, 24, 18, 0, 0),
            Make(Recurrence.Yearly, new DateTime(2026, 12, 24, 18, 0, 0)).NextOccurrence(new DateTime(2026, 12, 24, 18, 1, 0)));
}

public class AlarmTests
{
    private static readonly DateTime Termin = new(2026, 12, 16, 14, 0, 0);

    [Theory]
    [InlineData(0, 13, 59, false)]
    [InlineData(0, 14, 0, true)]
    [InlineData(10, 13, 49, false)]
    [InlineData(10, 13, 50, true)]
    [InlineData(10, 14, 5, true)]
    [InlineData(-5, 13, 59, false)] // negative Werte zählen wie 0
    public void Warnung_beginnt_zur_Vorwarnzeit(int lead, int hour, int minute, bool expected)
    {
        var note = new Note { Time = Termin };
        Assert.Equal(expected, note.IsDue(new DateTime(2026, 12, 16, hour, minute, 0), lead));
    }
}
