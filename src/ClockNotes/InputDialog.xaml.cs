using System.Windows;

namespace ClockNotes;

/// <summary>Kleiner Dialog für eine einzeilige Texteingabe.</summary>
public partial class InputDialog : Window
{
    public string Value => Input.Text.Trim();

    public InputDialog(string title, string prompt, string initial = "")
    {
        InitializeComponent();
        Title = title;
        Prompt.Text = prompt;
        Input.Text = initial;
        Loaded += (_, _) =>
        {
            Input.Focus();
            Input.SelectAll();
        };
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (Value.Length == 0)
        {
            return;
        }
        DialogResult = true;
    }

    public static string? Ask(string title, string prompt, string initial = "")
    {
        var dialog = new InputDialog(title, prompt, initial);
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }
}
