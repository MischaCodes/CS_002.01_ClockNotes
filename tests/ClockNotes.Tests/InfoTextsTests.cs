// Tests der Info-Texte: Jeder Abschnitt hat Überschrift und Text, Überschriften sind eindeutig.
using ClockNotes;
using Xunit;

namespace ClockNotes.Tests;

/// <summary>Tests für <see cref="InfoTexts"/>.</summary>
public class InfoTextsTests
{
    [Fact]
    public void Abschnitte_sind_vollstaendig_und_eindeutig()
    {
        Assert.NotEmpty(InfoTexts.Sections);
        Assert.All(InfoTexts.Sections, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Heading));
            Assert.True(s.Text.Length > 20, s.Heading);
        });
        Assert.Equal(InfoTexts.Sections.Count, InfoTexts.Sections.Select(s => s.Heading).Distinct().Count());
    }

    [Fact]
    // Die Erklärung nennt alle Serienwörter, die der Eingabe-Parser versteht.
    public void Serienwoerter_stehen_im_Text()
    {
        var all = string.Join(" ", InfoTexts.Sections.Select(s => s.Text));
        foreach (var word in new[] { "täglich", "werktags", "wöchentlich", "monatlich", "jährlich", "montags", "sonntags" })
        {
            Assert.Contains(word, all);
        }
    }
}
