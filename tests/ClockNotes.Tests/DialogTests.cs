// Tests für die Dialoge: Sie stellen sicher, dass sich ein Fenster überhaupt aufbauen lässt
// (XAML korrekt, Ressourcen gefunden) und die Einstellungen anzeigt.
using System.Windows;
using ClockNotes;
using Xunit;

namespace ClockNotes.Tests;

/// <summary>Tests für die Dialogfenster.</summary>
public class DialogTests
{
    /// <summary>WPF-Fenster brauchen einen STA-Thread und die Ressourcen aus App.xaml.</summary>
    private static void OnSta(Action action)
    {
        // Fehler aus dem Hintergrundthread merken und im Testthread erneut auslösen, damit xUnit sie als Testfehler zeigt.
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null)
        {
            throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }

    [Fact]
    // Zwei Werte der Einstellungen müssen sich in den Eingabefeldern wiederfinden.
    public void Einstellungsdialog_laesst_sich_oeffnen_und_zeigt_die_Werte()
    {
        OnSta(() =>
        {
            // App.xaml laden, damit Stile wie „FlatButton“ und Farben („Bg“, „Fg“) vorhanden sind.
            var app = new App();
            app.InitializeComponent();
            var settings = new Settings { AlarmLeadMinutes = 7, OutlookDays = 3 };
            var dialog = new OptionsDialog(settings);
            var lead = (System.Windows.Controls.TextBox)dialog.FindName("LeadBox");
            var days = (System.Windows.Controls.TextBox)dialog.FindName("DaysBox");
            Assert.Equal("7", lead.Text);
            Assert.Equal("3", days.Text);
        });
    }
}
