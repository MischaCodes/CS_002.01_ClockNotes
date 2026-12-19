using System.Collections.ObjectModel;
using System.Globalization;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ClockNotes;

/// <summary>Uhr mit Termin-Notizen; blinkt bei fälligen Terminen, bis sie quittiert werden.</summary>
public partial class MainWindow : Window
{
    private const int MaxVisible = 8;
    private const double Margin_ = 16;

    private readonly Settings _settings = Storage.LoadSettings();
    private readonly List<Note> _notes = Storage.LoadNotes();
    private readonly ObservableCollection<NoteView> _views = [];
    private readonly Dictionary<string, NoteView> _viewById = [];
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly DispatcherTimer _syncTimer = new() { Interval = TimeSpan.FromMinutes(5) };

    private Line? _hourHand, _minuteHand, _secondHand;
    private TextBlock? _dateLabel;
    private readonly TextBlock[] _digits = new TextBlock[6]; // HH MM SS, je zwei Ziffernfelder
    private readonly TextBlock[] _colons = new TextBlock[2];
    private bool _blink;
    private System.Windows.Forms.NotifyIcon? _tray;

    public MainWindow()
    {
        InitializeComponent();
        _notes.RemoveAll(n => n.Done && n.Time < DateTime.Now.AddDays(-2));
        Autostart.Apply(_settings.Autostart);
        Storage.SaveSettings(_settings); // legt beim ersten Start die Voreinstellungen an
        NotesList.ItemsSource = _views;
        BuildClock();
        Topmost = _settings.AlwaysOnTop;
        Refresh();
        _tick.Tick += (_, _) => Tick();
        _syncTimer.Tick += async (_, _) => await SyncOutlookAsync(manual: false);
    }

    // ---------- Fenster ----------

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_settings.Left is { } left && _settings.Top is { } top && IsOnScreen(left, top))
        {
            Left = left;
            Top = top;
        }
        else
        {
            PlaceTopRight();
        }
        ApplyTray();
        if (!_settings.WindowVisible && _tray != null)
        {
            // Hide() direkt in Loaded wird von WPF beim Anzeigen wieder überschrieben.
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, Hide);
        }
        Tick();
        _tick.Start();
        if (_settings.OutlookEnabled)
        {
            _syncTimer.Start();
            _ = SyncOutlookAsync(manual: false);
        }
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_settings.Left is null)
        {
            PlaceTopRight();
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        Storage.SaveSettings(_settings);
        Storage.SaveNotes(_notes);
        _tray?.Dispose(); // sonst bleibt das Symbol bis zum nächsten Mausüberflug stehen
    }

    private static bool IsOnScreen(double left, double top) =>
        left > SystemParameters.VirtualScreenLeft - 50 && top > SystemParameters.VirtualScreenTop - 50
        && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 50
        && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 50;

    private void PlaceTopRight()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - Margin_;
        Top = area.Top + Margin_;
    }

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }
        DragMove();
        _settings.Left = Left;
        _settings.Top = Top;
        Storage.SaveSettings(_settings);
    }

    // ---------- Uhr ----------

    // Stile: 0 Digital, 1 Digital groß, 2 Analog klassisch, 3 Analog schlicht, 4 Analog 3D, 5 Digital 3D
    private bool IsAnalog => _settings.ClockStyle is 2 or 3;
    private bool IsAnalog3D => _settings.ClockStyle == 4;
    private bool IsDigital3D => _settings.ClockStyle == 5;

    private Viewport3D? _view3D;
    private AnalogClock3D? _analog3D;
    private DigitalSlab3D? _slab;
    private string _slabKey = "";

    private void BuildClock()
    {
        // Reste einer früheren 3D-Uhr entfernen, die Ziffernreihe wieder an ihren Platz setzen.
        _slab = null;
        _slabKey = "";
        if (_view3D != null)
        {
            (_view3D.Parent as Panel)?.Children.Remove(_view3D);
            _view3D = null;
        }
        _analog3D = null;
        if (!DigitalPanel.Children.Contains(TimeRow))
        {
            DigitalPanel.Children.Insert(0, TimeRow);
        }

        DigitalPanel.Visibility = IsAnalog || IsAnalog3D ? Visibility.Collapsed : Visibility.Visible;
        AnalogCanvas.Visibility = IsAnalog ? Visibility.Visible : Visibility.Collapsed;
        if (IsAnalog3D)
        {
            _analog3D = new AnalogClock3D(190);
            _view3D = _analog3D.View;
            ClockGrid.Children.Add(_view3D);
            return;
        }
        if (!IsAnalog)
        {
            BuildDigits(_settings.ClockStyle == 1 ? 54 : IsDigital3D ? 36 : 40);
            if (IsDigital3D)
            {
                TimeRow.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var size = TimeRow.DesiredSize;
                _slab = new DigitalSlab3D(size.Width, size.Height);
                _view3D = _slab.View;
                DigitalPanel.Children.Remove(TimeRow); // wird nur noch als Bild gerendert
                DigitalPanel.Children.Insert(0, _view3D);
            }
            return;
        }

        AnalogCanvas.Children.Clear();
        const double c = 75, r = 72;
        var face = new Ellipse
        {
            Width = 2 * r, Height = 2 * r,
            Fill = new SolidColorBrush(Color.FromArgb(0x22, 255, 255, 255)),
            Stroke = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255)), StrokeThickness = 1.5,
        };
        Canvas.SetLeft(face, c - r);
        Canvas.SetTop(face, c - r);
        AnalogCanvas.Children.Add(face);

        var classic = _settings.ClockStyle == 2;
        for (var i = 0; i < 60; i++)
        {
            var hour = i % 5 == 0;
            if (!classic && i % 15 != 0)
            {
                continue;
            }
            var len = hour ? 9 : 4;
            var a = i * 6 * Math.PI / 180;
            AnalogCanvas.Children.Add(new Line
            {
                X1 = c + Math.Sin(a) * (r - 3), Y1 = c - Math.Cos(a) * (r - 3),
                X2 = c + Math.Sin(a) * (r - 3 - len), Y2 = c - Math.Cos(a) * (r - 3 - len),
                Stroke = Brushes.White, StrokeThickness = hour ? 2 : 1,
            });
        }
        if (classic)
        {
            for (var h = 1; h <= 12; h++)
            {
                var a = h * 30 * Math.PI / 180;
                var t = new TextBlock { Text = h.ToString(), Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold };
                t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(t, c + Math.Sin(a) * 54 - t.DesiredSize.Width / 2);
                Canvas.SetTop(t, c - Math.Cos(a) * 54 - t.DesiredSize.Height / 2);
                AnalogCanvas.Children.Add(t);
            }
        }
        // Datumsfenster unterhalb der Mitte, die Zeiger laufen darüber.
        _dateLabel = new TextBlock
        {
            Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var dateBox = new Border
        {
            Width = 52, Height = 16, CornerRadius = new CornerRadius(3), Child = _dateLabel,
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x0B, 0x10, 0x18)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255)), BorderThickness = new Thickness(1),
        };
        Canvas.SetLeft(dateBox, c - 26);
        Canvas.SetTop(dateBox, c + 26);
        AnalogCanvas.Children.Add(dateBox);

        _hourHand = Hand(40, 4, Brushes.White);
        _minuteHand = Hand(58, 3, Brushes.White);
        _secondHand = Hand(64, 1.2, new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)));
        var hub = new Ellipse { Width = 8, Height = 8, Fill = Brushes.White };
        Canvas.SetLeft(hub, c - 4);
        Canvas.SetTop(hub, c - 4);
        AnalogCanvas.Children.Add(hub);
    }

    /// <summary>
    /// Baut Stunden, Minuten und Sekunden als eigene Felder mit festen Ziffernbreiten,
    /// damit die Anzeige beim Zählen nicht springt.
    /// </summary>
    private void BuildDigits(double fontSize)
    {
        var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeights.Light, FontStretches.Normal);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double Measure(string s) => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            typeface, fontSize, Brushes.White, dpi).WidthIncludingTrailingWhitespace;

        var cell = Enumerable.Range(0, 10).Max(d => Measure(d.ToString())) + 1;
        var colon = Measure(":") + 2;

        TimeRow.Children.Clear();
        for (var field = 0; field < 3; field++)
        {
            if (field > 0)
            {
                _colons[field - 1] = Digit(":", colon, fontSize);
                TimeRow.Children.Add(_colons[field - 1]);
            }
            for (var i = 0; i < 2; i++)
            {
                _digits[field * 2 + i] = Digit("0", cell, fontSize);
                TimeRow.Children.Add(_digits[field * 2 + i]);
            }
        }
    }

    private static TextBlock Digit(string text, double width, double fontSize) => new()
    {
        Text = text, Width = width, FontSize = fontSize, FontWeight = FontWeights.Light,
        TextAlignment = TextAlignment.Center, Foreground = (Brush)Application.Current.Resources["Fg"],
    };

    private static void SetDigit(TextBlock box, char c)
    {
        var s = c.ToString();
        if (box.Text != s)
        {
            box.Text = s;
        }
    }

    private Line Hand(double length, double thickness, Brush brush)
    {
        var line = new Line
        {
            X1 = 75, Y1 = 75, X2 = 75, Y2 = 75 - length,
            Stroke = brush, StrokeThickness = thickness, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, RenderTransform = new RotateTransform(0, 75, 75),
        };
        AnalogCanvas.Children.Add(line);
        return line;
    }

    private void UpdateClock(DateTime now)
    {
        var culture = CultureInfo.CurrentCulture;
        if (IsAnalog3D)
        {
            _analog3D?.Update(now, _settings.ShowSeconds);
            return;
        }
        if (IsAnalog)
        {
            Rotate(_hourHand, now.Hour % 12 * 30 + now.Minute * 0.5);
            Rotate(_minuteHand, now.Minute * 6 + now.Second * 0.1);
            Rotate(_secondHand, now.Second * 6);
            if (_dateLabel != null)
            {
                _dateLabel.Text = now.ToString("ddd dd.MM.", culture);
            }
            if (_secondHand != null)
            {
                _secondHand.Visibility = _settings.ShowSeconds ? Visibility.Visible : Visibility.Collapsed;
            }
            return;
        }
        var hhmmss = now.ToString("HHmmss", CultureInfo.InvariantCulture);
        for (var i = 0; i < 6; i++)
        {
            SetDigit(_digits[i], hhmmss[i]);
        }
        var seconds = _settings.ShowSeconds ? Visibility.Visible : Visibility.Collapsed;
        _digits[4].Visibility = _digits[5].Visibility = _colons[1].Visibility = seconds;
        if (_slab != null)
        {
            var key = hhmmss + (_settings.ShowSeconds ? "s" : "");
            if (key != _slabKey)
            {
                _slabKey = key;
                _slab.Update(TimeRow);
            }
        }
        DateText.Text = _settings.ClockStyle == 1
            ? now.ToString("dddd, d. MMMM yyyy", culture)
            : now.ToString("ddd dd.MM.", culture);
    }

    private static void Rotate(Line? hand, double angle)
    {
        if (hand?.RenderTransform is RotateTransform rt)
        {
            rt.Angle = angle;
        }
    }

    // ---------- Alarm ----------

    private void Tick()
    {
        var now = DateTime.Now;
        UpdateClock(now);

        var anyAlarm = false;
        var newAlarm = false;
        foreach (var v in _views)
        {
            if (!v.IsAlarm && v.Note.IsDue(now, _settings.AlarmLeadMinutes))
            {
                v.IsAlarm = true;
                newAlarm = true;
            }
            if (v.IsAlarm)
            {
                anyAlarm = true;
                v.Blink = _blink;
            }
        }
        _blink = !_blink;

        if (newAlarm)
        {
            if (!IsVisible)
            {
                ShowWindow(); // Alarm holt ein ausgeblendetes Fenster zurück
            }
            _tray?.ShowBalloonTip(5000, "ClockNotes", string.Join("\n", _views.Where(v => v.IsAlarm).Take(3).Select(v => v.TimeText + " " + v.Text)),
                System.Windows.Forms.ToolTipIcon.Info);
            if (_settings.PlaySound)
            {
                SystemSounds.Exclamation.Play();
            }
        }
        // Bei Alarm immer nach vorn, auch wenn „Immer sichtbar“ aus ist.
        Topmost = _settings.AlwaysOnTop || anyAlarm;
    }

    private void Acknowledge(NoteView view)
    {
        var note = view.Note;
        if (note.Repeat == Recurrence.None)
        {
            note.Done = true;
        }
        else
        {
            // Serie: weiter zum nächsten Termin, die Zeile wird neu aufgebaut und blinkt nicht mehr.
            note.Time = note.NextOccurrence(DateTime.Now);
            _viewById.Remove(note.Id);
        }
        Save();
        Refresh();
    }

    private void Note_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && sender is FrameworkElement { DataContext: NoteView { IsAlarm: false } editable })
        {
            EditNote(editable);
            e.Handled = true;
            return;
        }
        // Quittiert wird nur durch Klick auf den Text selbst, nicht auf Uhrzeit, Rand oder leere Zeilenfläche.
        if (e.OriginalSource is FrameworkElement { Tag: "ack" }
            && sender is FrameworkElement { DataContext: NoteView { IsAlarm: true } view })
        {
            Acknowledge(view);
            e.Handled = true; // kein Fensterverschieben beim Quittieren
        }
    }

    private static NoteView? NoteOf(object sender) =>
        sender is MenuItem { Parent: ContextMenu { PlacementTarget: FrameworkElement { DataContext: NoteView v } } } ? v : null;

    private void NoteEdit_Click(object sender, RoutedEventArgs e)
    {
        if (NoteOf(sender) is { } v)
        {
            EditNote(v);
        }
    }

    private void EditNote(NoteView view)
    {
        var note = view.Note;
        if (note.FromOutlook)
        {
            MessageBox.Show("Outlook-Termine werden in Outlook geändert und beim Abgleich übernommen.", "ClockNotes");
            return;
        }
        var input = InputDialog.Ask("Termin bearbeiten",
            "Eingabe wie beim Anlegen: „[Serie] [TT.MM.JJJJ] HH:mm Text“.", NoteParser.Format(note));
        if (input is null)
        {
            return;
        }
        if (NoteParser.Parse(input, DateTime.Now) is not { } edited)
        {
            MessageBox.Show("Bitte „[Serie] [TT.MM.JJJJ] HH:mm Text“ eingeben.", "Termin bearbeiten");
            return;
        }
        note.Time = edited.Time;
        note.Text = edited.Text;
        note.Repeat = edited.Repeat;
        note.Anchor = edited.Anchor;
        note.Done = false;
        _viewById.Remove(note.Id); // Zeile neu aufbauen: Alarmzustand und Anzeige zurücksetzen
        Save();
        Refresh();
    }

    private void NoteAck_Click(object sender, RoutedEventArgs e)
    {
        if (NoteOf(sender) is { } v)
        {
            Acknowledge(v);
        }
    }

    private void NoteDelete_Click(object sender, RoutedEventArgs e)
    {
        if (NoteOf(sender) is not { } v)
        {
            return;
        }
        // Outlook-Termine nur als erledigt markieren, sonst kämen sie beim Abgleich wieder.
        if (v.Note.FromOutlook)
        {
            v.Note.Done = true;
        }
        else
        {
            _notes.Remove(v.Note);
        }
        Save();
        Refresh();
    }

    // ---------- Liste ----------

    private void Save() => Storage.SaveNotes(_notes);

    private void Refresh()
    {
        var wanted = _notes.Where(n => !n.Done).OrderBy(n => n.Time).Take(MaxVisible).ToList();
        _views.Clear();
        foreach (var n in wanted)
        {
            if (!_viewById.TryGetValue(n.Id, out var view) || !ReferenceEquals(view.Note, n))
            {
                view = new NoteView(n);
                _viewById[n.Id] = view;
            }
            _views.Add(view);
        }
        UpdateTrayText();
        foreach (var stale in _viewById.Keys.Where(k => wanted.All(n => n.Id != k)).ToList())
        {
            _viewById.Remove(stale);
        }
    }

    private void AddNote_Click(object sender, RoutedEventArgs e)
    {
        var input = InputDialog.Ask("Termin hinzufügen",
            "Eingabe: „HH:mm Text“, für ein anderes Datum „TT.MM. HH:mm Text“.\nSerien: täglich, werktags, wöchentlich, monatlich, jährlich\noder montags … sonntags davor, z. B. „werktags 08:30 Standup“.");
        if (input is null)
        {
            return;
        }
        if (NoteParser.Parse(input, DateTime.Now) is not { } note)
        {
            MessageBox.Show("Bitte „[Serie] [TT.MM.] HH:mm Text“ eingeben, z. B. „14:30 Zahnarzt“ oder „montags 09:00 Teamrunde“.", "Termin hinzufügen");
            return;
        }
        _notes.Add(note);
        Save();
        Refresh();
    }

    // ---------- Menü ----------

    private void MainMenu_Opened(object sender, RoutedEventArgs e)
    {
        Style0.IsChecked = _settings.ClockStyle == 0;
        Style1.IsChecked = _settings.ClockStyle == 1;
        Style2.IsChecked = _settings.ClockStyle == 2;
        Style3.IsChecked = _settings.ClockStyle == 3;
        Style4.IsChecked = _settings.ClockStyle == 4;
        Style5.IsChecked = _settings.ClockStyle == 5;
        TopmostItem.IsChecked = _settings.AlwaysOnTop;
        HideItem.IsEnabled = _tray != null;
        SyncItem.Visibility = _settings.OutlookEnabled ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Style_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && int.TryParse(tag, out var style))
        {
            _settings.ClockStyle = style;
            Storage.SaveSettings(_settings);
            BuildClock();
            UpdateClock(DateTime.Now);
        }
    }

    private void Topmost_Click(object sender, RoutedEventArgs e)
    {
        _settings.AlwaysOnTop = TopmostItem.IsChecked;
        Storage.SaveSettings(_settings);
        Topmost = _settings.AlwaysOnTop;
    }

    private void ResetPosition_Click(object sender, RoutedEventArgs e)
    {
        _settings.Left = null;
        _settings.Top = null;
        Storage.SaveSettings(_settings);
        PlaceTopRight();
    }

    private async void Options_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OptionsDialog(_settings);
        if (dialog.ShowDialog() != true)
        {
            return;
        }
        Storage.SaveSettings(_settings);
        Autostart.Apply(_settings.Autostart);
        ApplyTray();
        UpdateClock(DateTime.Now);
        if (_settings.OutlookEnabled)
        {
            _syncTimer.Start();
            await SyncOutlookAsync(manual: true);
        }
        else
        {
            _syncTimer.Stop();
        }
    }

    private async void Sync_Click(object sender, RoutedEventArgs e) => await SyncOutlookAsync(manual: true);

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void Hide_Click(object sender, RoutedEventArgs e) => HideWindow();

    // ---------- Tray ----------

    private void ApplyTray()
    {
        _tray?.Dispose();
        _tray = null;
        if (!_settings.ShowTrayIcon)
        {
            if (!IsVisible)
            {
                ShowWindow(); // ohne Tray-Symbol gäbe es sonst keinen Weg zurück
            }
            return;
        }

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Anzeigen / Ausblenden", null, (_, _) => ToggleVisible());
        menu.Items.Add("Termin hinzufügen …", null, (_, _) => { ShowWindow(); AddNote_Click(this, new RoutedEventArgs()); });
        menu.Items.Add("Einstellungen …", null, (_, _) => { ShowWindow(); Options_Click(this, new RoutedEventArgs()); });
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Beenden", null, (_, _) => Close());

        System.Drawing.Icon icon;
        try
        {
            icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application;
        }
        catch (Exception)
        {
            icon = System.Drawing.SystemIcons.Application;
        }
        _tray = new System.Windows.Forms.NotifyIcon { Icon = icon, Text = "ClockNotes", ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Left)
            {
                ToggleVisible();
            }
        };
        UpdateTrayText();
    }

    private void UpdateTrayText()
    {
        if (_tray is null)
        {
            return;
        }
        var next = _views.FirstOrDefault();
        var text = next is null ? "ClockNotes" : "ClockNotes: " + next.TimeText + " " + next.Text;
        _tray.Text = text.Length > 63 ? text[..62] + "…" : text; // NotifyIcon erlaubt höchstens 63 Zeichen
    }

    private void ToggleVisible()
    {
        if (IsVisible)
        {
            HideWindow();
        }
        else
        {
            ShowWindow();
        }
    }

    private void HideWindow()
    {
        if (_tray is null)
        {
            return;
        }
        Hide();
        _settings.WindowVisible = false;
        Storage.SaveSettings(_settings);
    }

    private void ShowWindow()
    {
        Show();
        _settings.WindowVisible = true;
        Storage.SaveSettings(_settings);
    }

    // ---------- Outlook (wahlweise) ----------

    private async Task SyncOutlookAsync(bool manual)
    {
        if (!_settings.OutlookEnabled)
        {
            return;
        }
        var (items, error) = await OutlookSync.FetchAsync(_settings, interactive: manual);
        if (error != null)
        {
            if (manual)
            {
                MessageBox.Show("Outlook-Abgleich nicht möglich:\n" + error, "ClockNotes");
            }
            return;
        }

        var now = DateTime.Now;
        var fetched = items.Select(i => i.Id).ToHashSet();
        foreach (var item in items)
        {
            var note = _notes.FirstOrDefault(n => n.Id == item.Id);
            if (note is null)
            {
                _notes.Add(new Note
                {
                    Id = item.Id, Time = item.Start, Text = item.Subject, FromOutlook = true,
                    Done = item.Start < now, // Vergangenes blinkt nicht nachträglich
                });
            }
            else
            {
                note.Time = item.Start;
                note.Text = item.Subject;
            }
        }
        // In Outlook gelöschte oder verschobene Termine verschwinden auch hier.
        _notes.RemoveAll(n => n.FromOutlook && !n.Done && n.Time >= DateTime.Today && !fetched.Contains(n.Id));
        Save();
        Refresh();
    }
}
