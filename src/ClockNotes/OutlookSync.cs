using System.Globalization;
using System.Runtime.InteropServices;

namespace ClockNotes;

/// <summary>Termin aus dem Outlook-Kalender.</summary>
public sealed record OutlookItem(string Id, DateTime Start, string Subject);

/// <summary>
/// Liest Termine aus dem Standardkalender des klassischen Outlook (per COM, spät gebunden).
/// Das neue Outlook (One Outlook) bietet diese Schnittstelle nicht.
/// </summary>
public static class OutlookSync
{
    /// <summary>Outlook-Konstante olFolderCalendar: der Standardordner „Kalender“.</summary>
    private const int FolderCalendar = 9;

    /// <summary>Holt die Termine je nach Einstellung aus dem klassischen oder dem neuen Outlook.</summary>
    public static Task<(List<OutlookItem> Items, string? Error)> FetchAsync(Settings settings, bool interactive) =>
        settings.OutlookMode == 1
            ? GraphSync.FetchAsync(settings.GraphClientId, settings.GraphTenant, settings.OutlookDays, interactive)
            : FetchClassicAsync(settings.OutlookDays);

    /// <summary>
    /// Führt die COM-Abfrage auf einem eigenen Thread aus. Outlook-COM verlangt einen STA-Thread
    /// (Single-Threaded Apartment) und würde sonst die Oberfläche blockieren.
    /// </summary>
    private static Task<(List<OutlookItem> Items, string? Error)> FetchClassicAsync(int days)
    {
        // Brücke zwischen dem eigenen Thread und dem await des Aufrufers.
        var tcs = new TaskCompletionSource<(List<OutlookItem>, string?)>();
        var thread = new Thread(() =>
        {
            try
            {
                tcs.SetResult((Fetch(days), null));
            }
            catch (Exception ex)
            {
                tcs.SetResult(([], ex.Message));
            }
        });
        // STA ist für COM-Objekte von Outlook Pflicht. Hintergrund-Thread: hält das Programm beim Beenden nicht auf.
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }

    /// <summary>Liest die Termine synchron aus dem klassischen Outlook. Muss auf einem STA-Thread laufen.</summary>
    private static List<OutlookItem> Fetch(int days)
    {
        // Spät gebunden (dynamic): Das Programm braucht keine Outlook-Bibliotheken und läuft auch ohne Outlook.
        var type = Type.GetTypeFromProgID("Outlook.Application")
            ?? throw new InvalidOperationException("Klassisches Outlook ist nicht installiert.");
        dynamic app = Activator.CreateInstance(type)!;
        var result = new List<OutlookItem>();
        object? items = null;
        try
        {
            dynamic ns = app.GetNamespace("MAPI");
            dynamic folder = ns.GetDefaultFolder(FolderCalendar);
            dynamic all = folder.Items;
            // Serientermine in einzelne Vorkommen auflösen; das ist Voraussetzung für Restrict mit Datumsbereich.
            all.IncludeRecurrences = true;
            all.Sort("[Start]");
            var from = DateTime.Today;
            var to = DateTime.Today.AddDays(Math.Max(1, days));
            var culture = CultureInfo.CurrentCulture;
            // Filter im Format der Systemkultur, denn Outlook liest Datumsangaben in der Anzeigesprache.
            string filter = $"[Start] >= '{from.ToString("g", culture)}' AND [Start] <= '{to.ToString("g", culture)}'";
            items = all.Restrict(filter);
            foreach (dynamic item in (System.Collections.IEnumerable)items!)
            {
                try
                {
                    // Ganztägige Termine haben keine Uhrzeit und lösen keinen Alarm aus.
                    if (item.AllDayEvent)
                    {
                        continue;
                    }
                    DateTime start = item.Start;
                    string subject = item.Subject ?? "(ohne Betreff)";
                    // Id aus Outlook-EntryID und Startzeit: Serienvorkommen haben dieselbe EntryID, die Startzeit unterscheidet sie.
                    string id = (string)item.EntryID + "|" + start.ToString("yyyyMMddHHmm");
                    result.Add(new OutlookItem(id, start, subject));
                }
                catch (COMException)
                {
                    // Einzelnen defekten Eintrag überspringen.
                }
            }
        }
        // COM-Objekte freigeben, sonst bleibt Outlook im Hintergrund hängen.
        finally
        {
            if (items != null)
            {
                Marshal.ReleaseComObject(items);
            }
        }
        return result;
    }
}
