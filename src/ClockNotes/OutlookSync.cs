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
    private const int FolderCalendar = 9;

    /// <summary>Holt die Termine je nach Einstellung aus dem klassischen oder dem neuen Outlook.</summary>
    public static Task<(List<OutlookItem> Items, string? Error)> FetchAsync(Settings settings, bool interactive) =>
        settings.OutlookMode == 1
            ? GraphSync.FetchAsync(settings.GraphClientId, settings.GraphTenant, settings.OutlookDays, interactive)
            : FetchClassicAsync(settings.OutlookDays);

    private static Task<(List<OutlookItem> Items, string? Error)> FetchClassicAsync(int days)
    {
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
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }

    private static List<OutlookItem> Fetch(int days)
    {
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
            all.IncludeRecurrences = true;
            all.Sort("[Start]");
            var from = DateTime.Today;
            var to = DateTime.Today.AddDays(Math.Max(1, days));
            var culture = CultureInfo.CurrentCulture;
            string filter = $"[Start] >= '{from.ToString("g", culture)}' AND [Start] <= '{to.ToString("g", culture)}'";
            items = all.Restrict(filter);
            foreach (dynamic item in (System.Collections.IEnumerable)items!)
            {
                try
                {
                    if (item.AllDayEvent)
                    {
                        continue;
                    }
                    DateTime start = item.Start;
                    string subject = item.Subject ?? "(ohne Betreff)";
                    string id = (string)item.EntryID + "|" + start.ToString("yyyyMMddHHmm");
                    result.Add(new OutlookItem(id, start, subject));
                }
                catch (COMException)
                {
                    // Einzelnen defekten Eintrag überspringen.
                }
            }
        }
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
