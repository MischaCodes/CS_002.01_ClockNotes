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

    /// <summary>Legt die App (Stile, Farben) einmalig an; pro Prozess ist nur eine Application erlaubt.</summary>
    private static void EnsureApp()
    {
        if (Application.Current is null)
        {
            new App().InitializeComponent();
        }
    }

    [Fact]
    // Ein Klick im Kalender setzt das Datum in die Eingabezeile; ohne Kalender bleibt er verborgen.
    public void Eingabedialog_Kalender_setzt_das_Datum()
    {
        OnSta(() =>
        {
            EnsureApp();
            var dialog = new InputDialog("Termin", "Text", "14:30 Zahnarzt", withCalendar: true);
            var cal = (System.Windows.Controls.Calendar)dialog.FindName("Cal");
            var button = (System.Windows.Controls.Primitives.ToggleButton)dialog.FindName("CalButton");
            var input = (System.Windows.Controls.TextBox)dialog.FindName("Input");
            Assert.Equal(Visibility.Visible, button.Visibility);
            cal.SelectedDate = new DateTime(2026, 12, 24);
            Assert.Equal("24.12.2026 14:30 Zahnarzt", input.Text);

            var plain = new InputDialog("Frage", "Text");
            Assert.Equal(Visibility.Collapsed, ((System.Windows.Controls.Primitives.ToggleButton)plain.FindName("CalButton")).Visibility);
        });
    }

    [Fact]
    // Zwei Werte der Einstellungen müssen sich in den Eingabefeldern wiederfinden.
    public void Einstellungsdialog_laesst_sich_oeffnen_und_zeigt_die_Werte()
    {
        OnSta(() =>
        {
            // App.xaml laden, damit Stile wie „FlatButton“ und Farben („Bg“, „Fg“) vorhanden sind.
            EnsureApp();
            var settings = new Settings { AlarmLeadMinutes = 7, OutlookDays = 3 };
            var dialog = new OptionsDialog(settings);
            var lead = (System.Windows.Controls.TextBox)dialog.FindName("LeadBox");
            var days = (System.Windows.Controls.TextBox)dialog.FindName("DaysBox");
            Assert.Equal("7", lead.Text);
            Assert.Equal("3", days.Text);
        });
    }
}
