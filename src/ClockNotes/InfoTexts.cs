namespace ClockNotes;

/// <summary>Die Erklärtexte des Infofensters (Menü „Info …“). Ohne Oberfläche, daher testbar.</summary>
public static class InfoTexts
{
    /// <summary>Die Abschnitte in Anzeigereihenfolge: Überschrift und Text.</summary>
    public static readonly IReadOnlyList<(string Heading, string Text)> Sections =
    [
        ("Termin hinzufügen",
            "Menü „Termin hinzufügen …“. Eingabe „HH:mm Text“, z. B. „14:30 Zahnarzt anrufen“. Liegt die Zeit schon hinter dir, gilt morgen. Für ein anderes Datum „TT.MM. HH:mm Text“ oder „TT.MM.JJJJ HH:mm Text“. Das kleine Kalender-Symbol neben dem Eingabefeld setzt das Datum per Klick in die Zeile."),
        ("Serien",
            "Ein Wort vor der Zeit macht den Termin zur Serie: täglich, werktags, wöchentlich, monatlich, jährlich oder ein Wochentag (montags … sonntags). Beispiel: „werktags 08:30 Standup“. Ein Datum legt den Beginn fest. Serien tragen ein ↻ vor dem Text; nach dem Quittieren springt der Termin zum nächsten der Serie, Löschen entfernt die ganze Serie."),
        ("Terminliste",
            "Angezeigt werden die nächsten acht offenen Termine nach Zeit sortiert. Vor der Uhrzeit steht nichts (heute), „morgen“ oder das Datum; liegt ein Termin in einem anderen Jahr und mehr als 30 Tage entfernt, steht auch das Jahr dabei. Bei Terminen aus Outlook steht im Tooltip der Zeile „Outlook“."),
        ("Alarm",
            "Beginnt die Warnzeit vor einem Termin, blinkt die Zeile, ein Ton erklingt und bei verstecktem Fenster erscheint eine Sprechblase. Das Fenster kommt dabei kurz nach vorn, auch wenn „Immer sichtbar“ aus ist. Das Blinken endet erst mit dem Quittieren."),
        ("Quittieren",
            "Klick auf den Text der blinkenden Zeile (nicht auf Uhrzeit oder Rand) oder Rechtsklick › Quittieren. Ein einmaliger Termin gilt danach als erledigt, bei einer Serie rückt er zum nächsten Termin vor."),
        ("Warnzeit",
            "Unter „Einstellungen …“ legst du fest, wie viele Minuten vor dem Termin die Warnung beginnt (0 bis 1440, vorbelegt 2). 0 heißt genau zur Terminzeit. Die Zeit gilt für eigene Termine, Serien und Outlook-Termine; die Zeile zeigt weiter die Terminzeit, blinkt nur früher."),
        ("Bearbeiten und Löschen",
            "Doppelklick auf eine Zeile oder Rechtsklick › Bearbeiten … öffnet denselben Dialog mit der Eingabeform. Rechtsklick bietet außerdem Quittieren und Löschen. Outlook-Termine ändert man in Outlook; Löschen merkt sie hier nur als erledigt, damit sie nicht wiederkommen."),
        ("Uhr",
            "Menü „Uhr“: Digital, Digital groß mit Datum, Analog klassisch, Analog schlicht, Analog 3D und Digital 3D. Alle Analoguhren zeigen das Datum in einem Fenster unterhalb der Mitte."),
        ("Fenster und Tray",
            "„Immer sichtbar“ legt die Uhr über alle Fenster. „Position rechts oben“ setzt sie zurück, sonst lässt sie sich per Ziehen verschieben. „Ausblenden (Tray)“ versteckt das Fenster; das Programm läuft weiter und Alarme kommen trotzdem. Das Tray-Symbol unten rechts blendet per Linksklick ein und aus, sein Tooltip zeigt den nächsten Termin."),
        ("Outlook",
            "Unter „Einstellungen …“ lässt sich der Outlook-Kalender anbinden: klassisches Outlook (per COM) oder neues Outlook / Microsoft 365 (per Microsoft Graph, mit eigener App-Registrierung). „Outlook jetzt abgleichen“ holt die Termine der nächsten Tage (Standard 2) sofort.")
    ];
}
