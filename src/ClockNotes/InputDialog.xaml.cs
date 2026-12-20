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
    public InputDialog(string title, string prompt, string initial = "")
    {
        InitializeComponent();
        Title = title;
        Prompt.Text = prompt;
        Input.Text = initial;
        // Beim Öffnen den Cursor ins Feld setzen und den Text markieren, damit er direkt überschrieben werden kann.
        Loaded += (_, _) =>
        {
            Input.Focus();
            Input.SelectAll();
        };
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
    public static string? Ask(string title, string prompt, string initial = "")
    {
        var dialog = new InputDialog(title, prompt, initial);
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }
}
