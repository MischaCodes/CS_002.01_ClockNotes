using System.Windows;

namespace ClockNotes;

/// <summary>Einstellungen für Ton, Sekunden und die wahlweise Outlook-Anbindung.</summary>
public partial class OptionsDialog : Window
{
    private readonly Settings _settings;

    public OptionsDialog(Settings settings)
    {
        InitializeComponent();
        _settings = settings;
        SoundBox.IsChecked = settings.PlaySound;
        SecondsBox.IsChecked = settings.ShowSeconds;
        OutlookBox.IsChecked = settings.OutlookEnabled;
        DaysBox.Text = settings.OutlookDays.ToString();
        LeadBox.Text = settings.OutlookLeadMinutes.ToString();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(DaysBox.Text, out var days) || days is < 1 or > 30
            || !int.TryParse(LeadBox.Text, out var lead) || lead is < 0 or > 240)
        {
            MessageBox.Show(this, "Tage: 1 bis 30, Vorlauf: 0 bis 240 Minuten.", "Einstellungen");
            return;
        }
        _settings.PlaySound = SoundBox.IsChecked == true;
        _settings.ShowSeconds = SecondsBox.IsChecked == true;
        _settings.OutlookEnabled = OutlookBox.IsChecked == true;
        _settings.OutlookDays = days;
        _settings.OutlookLeadMinutes = lead;
        DialogResult = true;
    }
}
