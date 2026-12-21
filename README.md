# CS_002.01_ClockNotes

Kleine Uhr für den Desktop mit Termin-Notizen als Einzeiler. WPF, C# 13, .NET 9, nur Windows.
Rechts oben, rahmenlos und halbdurchsichtig. Fällige Termine blinken, bis sie quittiert werden.

## Bedienung

- Rechtsklick auf das Fenster öffnet das Menü.
- **Termin hinzufügen …**: Eingabe `HH:mm Text` (liegt die Zeit schon hinter uns, gilt morgen)
  oder `TT.MM. HH:mm Text` bzw. `TT.MM.JJJJ HH:mm Text`. Beispiel: `14:30 Zahnarzt anrufen`.
- **Serien**: ein Wort davor macht den Termin zur Serie: `täglich`, `werktags`, `wöchentlich`, `monatlich`,
  `jährlich` oder ein Wochentag (`montags` … `sonntags`). Beispiele: `werktags 08:30 Standup`,
  `montags 09:00 Teamrunde`, `monatlich 01.01.2027 09:00 Miete`. Das Datum legt Beginn, Wochentag und
  Monatstag fest. Serien tragen ein ↻ vor dem Text. Quittieren springt zum nächsten Termin der Serie.
  Löschen entfernt die ganze Serie. Ein Monatstag wie der 31. bleibt am Monatsende (28., 30. …).
- **Quittieren**: Klick auf den Text der blinkenden Zeile, nicht auf Uhrzeit oder Zeilenrand (oder Rechtsklick › Quittieren). Danach verschwindet der Termin.
- **Bearbeiten**: Doppelklick auf eine Zeile oder Rechtsklick › Bearbeiten …. Der Dialog zeigt den Termin in der
  Eingabeform (mit Datum und Serie) und nimmt dieselbe Form an. Outlook-Termine werden in Outlook geändert.
- Rechtsklick auf eine Zeile: Bearbeiten, Quittieren oder Löschen.
- Angezeigt werden die nächsten 8 offenen Termine. Vor der Uhrzeit steht nichts (heute), „morgen“ oder das Datum;
  die Angabe wird beim Tageswechsel aktualisiert. Liegt ein Termin in einem anderen Jahr und mehr als 30 Tage
  entfernt, steht das Jahr dabei (`21.12.27`).
- **Uhr**: Digital, Digital groß mit Datum, Analog klassisch, Analog schlicht, Analog 3D, Digital 3D.
  Bei der Digitaluhr haben Stunden, Minuten und Sekunden feste Felder, die Anzeige springt nicht.
  Alle Analoguhren (auch Analog 3D) zeigen das Datum in einem Fenster unterhalb der Mitte, z. B. „Sa 19.12.“.
  Die 3D-Uhren sind echte WPF-3D-Modelle, bewusst ohne Schräglage (frontal). Die Tiefe kommt aus Form, Licht
  und Schatten: Analog 3D hat ein gewölbtes Metallgehäuse mit vertieftem Zifferblatt und Zeiger in gestaffelter
  Höhe mit Schatten. Digital 3D zeigt erhabene Ziffern mit Schatten auf einer Platte, die vertieft im
  Metallrahmen liegt.
- **Immer sichtbar**: an = liegt über allen Fenstern, aus = normales Fenster. Bei einem Alarm kommt es
  trotzdem kurz nach vorn.
- **Position rechts oben**: setzt die Position zurück. Sonst ist das Fenster per Ziehen frei verschiebbar.
- **Einstellungen …**: Warnzeit, Ton, Sekunden, Tray-Symbol, Autostart und die Outlook-Anbindung.
- **Warnzeit**: In den Einstellungen legen Sie fest, wie viele Minuten vor dem Termin die Warnung beginnt (Blinken, Ton,
  Sprechblase). `0` heißt genau zur Terminzeit, `10` zehn Minuten vorher. Die Zeit gilt für alle Einträge: eigene
  Termine, Serien und Outlook-Termine. Vorbelegt sind 2 Minuten. Gespeichert als `AlarmLeadMinutes` in `settings.json`, erlaubt sind 0 bis 1440.
  Die Zeile zeigt weiter die Terminzeit, sie blinkt nur früher.
- **Ausblenden (Tray)**: blendet das Fenster aus. Das Programm läuft weiter, Alarme kommen trotzdem.
- **Beenden** schließt das Programm.

## Einzelinstanz (Singleton)

Das Programm läuft nur einmal. Ein zweiter Start (Startmenü, Autostart, Doppelklick) blendet das Fenster der laufenden
Instanz ein – auch wenn es im Tray versteckt ist – und beendet sich sofort. Umgesetzt in `SingleInstance.cs`
(benannter Mutex pro Windows-Anmeldung plus Signal-Ereignis).

## Tray-Symbol

Ein Symbol im Infobereich der Taskleiste (unten rechts, evtl. hinter dem Pfeil „Ausgeblendete Symbole“).

Zusätzlich erscheint ClockNotes mit seinem Symbol als Schaltfläche in der Taskleiste, solange das Fenster sichtbar ist; ausgeblendet bleibt nur das Tray-Symbol.

- Linksklick blendet das Fenster ein oder aus. Der Tooltip zeigt den nächsten Termin.
- Rechtsklick: Anzeigen / Ausblenden, Termin hinzufügen, Einstellungen, Beenden.
- Bei einem fälligen Termin kommt ein ausgeblendetes Fenster zurück, zusätzlich erscheint eine Sprechblase.
- Ein- und ausblenden in den Einstellungen („Symbol im Infobereich anzeigen“) oder über `ShowTrayIcon` in `settings.json`.
  Ohne Tray-Symbol gibt es kein Ausblenden, das Fenster ist dann immer sichtbar.
- Ob das Fenster ausgeblendet ist, merkt sich `WindowVisible` für den nächsten Start.

## Outlook (wahlweise)

Standardmäßig aus. Unter „Einstellungen …“ einschalten und die Variante wählen. Beide Varianten liefern
dieselben Termine. Die Tage im Voraus (Standard 2) gelten für beide. Wie früh ein Outlook-Termin warnt, bestimmt die allgemeine Warnzeit
(siehe oben).

**Klassisches Outlook** (auf dem PC installiert): liest den Standardkalender per COM. Keine Anmeldung nötig.

**Neues Outlook / Microsoft 365 / Outlook.com**: Das neue Outlook hat keine COM-Schnittstelle. Der Abgleich
läuft über Microsoft Graph und braucht eine eigene App-Registrierung (einmalig, kostenlos):

1. Im Azure-Portal unter „Microsoft Entra ID › App-Registrierungen“ eine neue Registrierung anlegen.
   Kontotypen: „Konten in einem beliebigen Organisationsverzeichnis und persönliche Microsoft-Konten“.
2. Plattform „Mobil- und Desktopanwendungen“ hinzufügen, Umleitungs-URI `http://localhost`.
   Unter „Authentifizierung“ „Öffentliche Clientflows zulassen“ auf Ja setzen.
3. Unter „API-Berechtigungen“ Microsoft Graph, delegiert, `Calendars.Read` hinzufügen.
4. Die „Anwendungs-(Client-)ID“ in den Einstellungen eintragen. Mandant (`GraphTenant` in `settings.json`)
   bleibt `common`, bei Bedarf `organizations`, `consumers` oder eine Mandanten-ID.

Die erste Anmeldung öffnet den Browser über „Outlook jetzt abgleichen“. Danach hält ein verschlüsselter
Token-Cache (`graph.cache`, nur für Ihren Windows-Benutzer lesbar) die Anmeldung.

Abgleich beim Start, alle 5 Minuten und über „Outlook jetzt abgleichen“.

- Bereits vergangene Termine blinken nicht nachträglich. Ganztägige Termine werden übersprungen.
- In Outlook gelöschte Termine verschwinden hier beim nächsten Abgleich. Quittierte Termine kommen nicht wieder.
- Beide Anbindungen sind noch nicht gegen ein echtes Outlook beziehungsweise Konto getestet.

## Autostart

In den Einstellungen „Mit Windows starten“ ankreuzen oder in `settings.json` `"Autostart": true` setzen.
Das Programm trägt sich dazu im Run-Schlüssel des aktuellen Benutzers ein (`HKCU\...\Run`, keine
Administratorrechte nötig). Bei jedem Start wird der Eintrag mit dem aktuellen Pfad abgeglichen, und
bei `false` wird er entfernt. Standard: aus.

## Voreinstellungen

Digitaluhr, rechts oben, immer sichtbar, Sekunden an, Ton an, Warnzeit 0 Minuten, Tray-Symbol an, Autostart aus,
Outlook aus (klassisch, 2 Tage).
Die Datei `settings.json` entsteht beim ersten Start mit diesen Werten.

## Daten

Ablage unter `%MWG_DATASPACE%\CS_002.01_ClockNotes\` (ohne Variable: `D:\Dataspace\CS_002.01_ClockNotes\`):

- `notes.json`: die Termine (quittierte werden nach 2 Tagen entfernt). Serien tragen `Repeat` (`None`, `Daily`,
  `Weekdays`, `Weekly`, `Monthly`, `Yearly`) und `Anchor` (erster Termin der Serie); `Time` ist immer der nächste Termin.
- Die Uhr (`ClockStyle`): 0 Digital, 1 Digital groß, 2 Analog klassisch, 3 Analog schlicht, 4 Analog 3D, 5 Digital 3D.
- `settings.json`: Einstellungen und Position
- `graph.cache`: verschlüsselte Anmeldung für das neue Outlook (nur wenn genutzt)

## Installation

**Voraussetzungen**

- Windows 10 oder 11 (64 Bit). Die App ist eine WPF-Anwendung und läuft nur unter Windows.
- Die **.NET-9-Desktop-Runtime** (`Microsoft.WindowsDesktop.App 9.x`) zum Ausführen. Prüfen mit
  `dotnet --list-runtimes`. Fehlt sie, startet das Programm nicht. Download: dotnet.microsoft.com
  („.NET 9 Desktop Runtime“, x64). Zum Selbstbauen braucht man statt der Runtime das **.NET-9-SDK**.
- Optional für den Outlook-Abgleich: das **klassische Outlook** (installiert und mindestens einmal gestartet) oder für
  das neue Outlook / Microsoft 365 eine eigene App-Registrierung (siehe Abschnitt Outlook). Ohne beides läuft ClockNotes
  vollständig, nur ohne Outlook-Termine.

**Mit Skript (empfohlen)**

`install.ps1` im Projektordner erledigt Bauen, Kopieren und Verknüpfungen in einem Schritt, ohne Administratorrechte:

```powershell
.\install.ps1                                   # bauen, nach %LOCALAPPDATA%\Programs\ClockNotes, Startmenü-Verknüpfung
.\install.ps1 -DesktopShortcut -Autostart -Start  # zusätzlich Desktop-Verknüpfung, Autostart, Programmstart
.\install.ps1 -Uninstall                         # entfernen (Daten bleiben), mit -RemoveData auch die Daten
.\install.ps1 -WhatIf                            # nur anzeigen, was passieren würde
```

Weitere Schalter: `-InstallDir <Pfad>` (anderer Zielordner), `-NoBuild` (vorhandenen Ordner `publish` verwenden),
`-NoStartMenu`, `-SelfContained`, `-NoAutoInstall`, `-DotnetInstallDir <Pfad>`. Das Skript prüft die .NET-9-Desktop-Runtime
und das SDK (siehe unten). Es beendet nur Instanzen, die aus dem Installationsordner laufen, löscht einen Zielordner nur, wenn
er leer ist oder `ClockNotes.exe` enthält, und entfernt nur Verknüpfungen, die auf diese Installation zeigen.
`-Autostart` setzt den Run-Eintrag und `"Autostart": true` in `settings.json`, damit die App den Eintrag beim Start
nicht wieder entfernt.

**Fehlendes .NET wird automatisch installiert.** Fehlt die Desktop-Runtime (oder zum Bauen das SDK), versucht das
Skript es selbst zu beschaffen:

1. `winget install` (systemweit; Windows fragt dabei einmal nach Administratorrechten).
2. Sonst das offizielle `dotnet-install.ps1` von Microsoft, nur für Ihr Konto und ohne Administratorrechte.
   Das Skript setzt dann `DOTNET_ROOT` für Ihr Konto, **aber nur, wenn es sonst kein .NET auf dem PC gibt**
   (sonst würden andere .NET-Programme ihre Runtimes nicht mehr finden). Startmenü-Verknüpfungen sehen die
   neue Variable erst nach einer erneuten Windows-Anmeldung.
3. Gibt es ein systemweites .NET ohne Desktop-Runtime und weder winget noch Administratorrechte, bricht das Skript
   mit einer Erklärung ab. Dann hilft `-SelfContained`: Die Runtime wird in die App eingebaut (ca. 170 MB statt
   2 MB), der PC braucht keine Runtime.

`-NoAutoInstall` schaltet das Nachinstallieren ab, das Skript meldet dann nur, was fehlt.

Bei „Skript wird nicht ausgeführt“: einmal `powershell -ExecutionPolicy Bypass -File .\install.ps1` aufrufen.

**Von Hand**

Die Schritte, die das Skript abnimmt:

1. Bauen: `dotnet publish src/ClockNotes -c Release -o publish`
2. Den Ordner `publish\` an einen festen Ort kopieren, zum Beispiel
   `%LOCALAPPDATA%\Programs\ClockNotes\`. Die App läuft auch direkt aus `publish\` im Projektordner, dann darf
   der Ordner später nicht verschoben werden.
3. `ClockNotes.exe` starten. Beim ersten Start legt die App ihren Datenordner und die Dateien selbst an.
4. Verknüpfung: Rechtsklick auf `ClockNotes.exe` › „Weitere Optionen anzeigen“ › „Verknüpfung erstellen“, auf den Desktop
   legen, dann Rechtsklick auf die Verknüpfung › „An Taskleiste anheften“ (und bei Bedarf „An Start anheften“).
   Windows 11 erlaubt das Anheften nur über die Oberfläche, ein Programm kann es nicht selbst erledigen.
5. Autostart: in den Einstellungen „Mit Windows starten“ ankreuzen oder `"Autostart": true` in `settings.json`
   setzen (Abschnitt Autostart). Das Programm trägt sich selbst ein, ein manueller Eintrag im Startordner ist nicht nötig.

**Datenordner**

Die Daten liegen getrennt vom Programm unter `%MWG_DATASPACE%\CS_002.01_ClockNotes\`. Ist die Umgebungsvariable
`MWG_DATASPACE` nicht gesetzt, gilt `D:\Dataspace`. Existiert Laufwerk D: nicht, vorher `MWG_DATASPACE` auf einen
vorhandenen Ordner setzen (Systemsteuerung › Umgebungsvariablen für dieses Konto), sonst kann die App nichts
speichern. Beim Update bleibt der Datenordner unberührt, es genügt, den Programmordner zu ersetzen.

**Aktualisieren**

Laufende App beenden, neu bauen (`dotnet publish …`), den Programmordner ersetzen, App starten.
Die Daten bleiben erhalten.

**Deinstallieren**

1. App beenden (Tray-Symbol › Beenden, oder Rechtsklick › Beenden).
2. „Mit Windows starten“ in den Einstellungen abwählen. Das entfernt den Eintrag unter
   `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (Wert `ClockNotes`). Alternativ den Wert dort von Hand löschen.
3. Programmordner löschen und die Verknüpfungen entfernen.
4. Wer auch die Termine und Einstellungen loswerden will: den Datenordner `CS_002.01_ClockNotes` unter `MWG_DATASPACE`
   löschen. Darin liegt auch `graph.cache` (verschlüsselte Outlook-Anmeldung). Bei Nutzung des neuen Outlook zusätzlich
   die App-Registrierung im Azure-Portal löschen, falls sie nicht mehr gebraucht wird.


## Bauen und starten

```
dotnet build src/ClockNotes
dotnet publish src/ClockNotes -c Release -o publish
publish\ClockNotes.exe
```

## Tests

```
dotnet test tests/ClockNotes.Tests
```

Geprüft werden das Einlesen der Eingabe, die Serienberechnung und das Zurückformatieren beim Bearbeiten sowie, dass sich
die Dialoge öffnen lassen (23 Tests).

## Symbol und Taskleiste

Das Programmsymbol (Uhr mit Notizzettel) steckt in `src/ClockNotes/app.ico` mit den Größen 16 bis 256 Pixel. Es ist dreifach eingebunden:
als Symbol der EXE-Datei (`ApplicationIcon`), als eingebettete Ressource, die jedes Fenster als Fenster- und Taskleistensymbol setzt
(`Icon="/ClockNotes;component/app.ico"`), und als Tray-Symbol. Das Hauptfenster erscheint mit diesem Symbol als **Schaltfläche in der
Taskleiste**, solange es sichtbar ist; ausgeblendet bleibt nur das Tray-Symbol. Die von `install.ps1` angelegten Verknüpfungen tragen
das Symbol ausdrücklich ein, damit Windows nicht ein altes aus seinem Symbolcache zeigt.

## Quelltext

GitHub: `MischaCodes/CS_002.01_ClockNotes` (Zweig `main`).

## Offen

Serien für Outlook-Termine kommen aus Outlook selbst, eigene Ausnahmen einer Serie gibt es nicht.
