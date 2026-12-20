using System.Windows;

namespace ClockNotes;

/// <summary>
/// Einstiegspunkt der Anwendung. Das Programm läuft nur einmal (Singleton): Ein zweiter Start (auch über die
/// Startmenü-Verknüpfung) blendet das Fenster der laufenden Instanz ein und beendet sich sofort. Deshalb öffnet diese
/// Klasse das Hauptfenster selbst, statt es über StartupUri im XAML zu öffnen.
/// </summary>
public partial class App : Application
{
    /// <summary>Eindeutiger Name der Einzelinstanz-Sperre.</summary>
    private const string InstanceName = "CS_002.01_ClockNotes";

    /// <summary>Hält die Sperre, solange das Programm läuft.</summary>
    private SingleInstance? _single;

    /// <summary>Prüft, ob schon eine Instanz läuft; wenn nicht, wird das Hauptfenster geöffnet.</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _single = SingleInstance.TryAcquire(InstanceName, e.Args.Contains("--restart") ? TimeSpan.FromSeconds(10) : null);
        if (_single is null)
        {
            Shutdown();   // Es läuft schon eine Instanz; sie wurde benachrichtigt.
            return;
        }
        _single.ShowRequested += () => Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.BringToFront());

        new MainWindow().Show();
    }

    /// <summary>Gibt die Einzelinstanz-Sperre frei.</summary>
    protected override void OnExit(ExitEventArgs e)
    {
        _single?.Dispose();
        base.OnExit(e);
    }
}
