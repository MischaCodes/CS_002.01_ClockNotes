# C#_002.02_ClockNotes

Kleine Uhr für den Desktop mit Termin-Notizen als Einzeiler. WPF, C# 13, .NET 9, nur Windows.
Rechts oben, rahmenlos und halbdurchsichtig. Fällige Termine blinken, bis sie quittiert werden.

## Bedienung

- Rechtsklick auf das Fenster öffnet das Menü.
- **Termin hinzufügen …**: Eingabe `HH:mm Text` (liegt die Zeit schon hinter uns, gilt morgen)
  oder `TT.MM. HH:mm Text` bzw. `TT.MM.JJJJ HH:mm Text`. Beispiel: `14:30 Zahnarzt anrufen`.
- **Quittieren**: Klick auf die blinkende Zeile (oder Rechtsklick › Quittieren). Danach verschwindet der Termin.
- Rechtsklick auf eine Zeile: Quittieren oder Löschen.
- **Uhr**: Digital, Digital groß mit Datum, Analog klassisch, Analog schlicht.
- **Immer sichtbar**: an = liegt über allen Fenstern, aus = normales Fenster. Bei einem Alarm kommt es
  trotzdem kurz nach vorn.
- **Position rechts oben**: setzt die Position zurück. Sonst ist das Fenster per Ziehen frei verschiebbar.
- **Einstellungen …**: Ton, Sekunden und die Outlook-Anbindung.
- **Beenden** schließt das Programm.

Angezeigt werden die nächsten 8 offenen Termine.

## Outlook (wahlweise)

Standardmäßig aus. In den Einstellungen einschalten. Das Programm liest dann den Standardkalender des
**klassischen** Outlook (COM) und übernimmt die Termine der nächsten Tage. Das neue Outlook hat diese
Schnittstelle nicht.

- Tage im Voraus (Standard 2) und Vorlauf in Minuten (Standard 5): so früh blinkt ein Outlook-Termin vor Beginn.
- Abgleich beim Start, alle 5 Minuten und über „Outlook jetzt abgleichen“.
- Bereits vergangene Termine blinken nicht nachträglich. Ganztägige Termine werden übersprungen.
- In Outlook gelöschte Termine verschwinden hier beim nächsten Abgleich. Quittierte Termine kommen nicht wieder.
- Die Outlook-Anbindung ist noch nicht gegen ein echtes Outlook getestet.

## Voreinstellungen

Digitaluhr, rechts oben, immer sichtbar, Sekunden an, Ton an, Outlook aus (2 Tage, 5 Minuten Vorlauf).
Die Datei `settings.json` entsteht beim ersten Start mit diesen Werten.

## Daten

Ablage unter `%MWG_DATASPACE%\C#_002.02_ClockNotes\` (ohne Variable: `D:\Dataspace\C#_002.02_ClockNotes\`):

- `notes.json`: die Termine (quittierte werden nach 2 Tagen entfernt)
- `settings.json`: Einstellungen und Position

## Bauen und starten

```
dotnet build src/ClockNotes
dotnet publish src/ClockNotes -c Release -o publish
publish\ClockNotes.exe
```

## Offen

Autostart mit Windows, Tray-Symbol, Terminserien, Tests.
