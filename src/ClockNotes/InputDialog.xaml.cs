using System.Windows;

namespace ClockNotes;

/// <summary>Kleiner Dialog für eine einzeilige Texteingabe.</summary>
public partial class InputDialog : Window
{
    /// <summary>Der eingegebene Text ohne Leerzeichen an den Rändern.</summary>
    public string Value => Input.Text.Trim();

    /// <summary>Erstellt den Dialog.</summary>
    /// <param name="title">Fenstertitel.</param>
    /// <param name="prompt">Frage oder Anleitung über dem Eingabefeld.</param>
    /// <param name="initial">Vorbelegter Text (z. B. beim Bearbeiten).</param>
    /// <param name="withCalendar">Zeigt einen kleinen Kalender zur Datumsauswahl.</param>
    public InputDialog(string title, string prompt, string initial = "", bool withCalendar = false)
    {
        InitializeComponent();
        Title = title;
        Prompt.Text = prompt;
        Input.Text = initial;
        if (withCalendar)
        {
            CalButton.Visibility = Visibility.Visible;
            // Steht schon ein Datum in der Eingabe (Bearbeiten), im Kalender anzeigen; sonst heute.
            var date = NoteParser.DateOf(initial) ?? DateTime.Today;
            Cal.DisplayDate = date;
            if (NoteParser.DateOf(initial) is not null)
            {
                Cal.SelectedDate = date;
            }
        }
        // Beim Öffnen den Cursor ins Feld setzen und den Text markieren, damit er direkt überschrieben werden kann.
        Loaded += (_, _) =>
        {
            Input.Focus();
            Input.SelectAll();
        };
    }

    /// <summary>Tag im Kalender gewählt: Datum in die Eingabezeile übernehmen und zurück ins Feld springen.</summary>
    private void Cal_SelectedDatesChanged(object? sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (Cal.SelectedDate is not { } date)
        {
            return;
        }
        var text = NoteParser.WithDate(Input.Text, date);
        // Gleicher Wert (z. B. beim Start mit vorbelegtem Datum): nichts ändern, damit die Markierung bleibt.
        if (text != Input.Text)
        {
            Input.Text = text;
        }
        CalPopup.IsOpen = false;
        Input.Focus();
        Input.CaretIndex = Input.Text.Length;
    }

    /// <summary>OK: Leere Eingaben werden ignoriert, sonst wird der Dialog mit „Ja“ geschlossen.</summary>
    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (Value.Length == 0)
        {
            return;
        }
        DialogResult = true;
    }

    /// <summary>Zeigt den Dialog und liefert den Text, oder null bei Abbruch.</summary>
    public static string? Ask(string title, string prompt, string initial = "", bool withCalendar = false)
    {
        var dialog = new InputDialog(title, prompt, initial, withCalendar);
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }
}
