using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Identity.Client;

namespace ClockNotes;

/// <summary>
/// Liest den Standardkalender über Microsoft Graph (neues Outlook, Microsoft 365, Outlook.com).
/// Braucht eine eigene App-Registrierung (Client-ID) mit der delegierten Berechtigung Calendars.Read.
/// </summary>
public static class GraphSync
{
    /// <summary>Angeforderte Berechtigung: nur Kalender lesen (keine Schreib- und keine Mailrechte).</summary>
    private static readonly string[] Scopes = ["Calendars.Read"];
    /// <summary>Gemeinsamer HTTP-Client; er wird absichtlich nur einmal angelegt und wiederverwendet.</summary>
    private static readonly HttpClient Http = new();
    // Anmelde-Objekt von MSAL und der Schlüssel (Client-ID + Mandant), für den es erstellt wurde.
    // Ändern sich Client-ID oder Mandant, wird es neu aufgebaut.
    private static IPublicClientApplication? _app;
    private static string _appKey = "";

    /// <summary>Holt die Termine der nächsten Tage aus dem Kalender.</summary>
    /// <param name="clientId">Anwendungs-ID der eigenen App-Registrierung.</param>
    /// <param name="tenant">Mandant („common“, „organizations“, „consumers“ oder Mandanten-ID).</param>
    /// <param name="days">Wie viele Tage im Voraus gelesen wird.</param>
    /// <param name="interactive">Wahr: Falls nötig ein Anmeldefenster zeigen. Falsch: nur still im Hintergrund.</param>
    /// <returns>Die Termine, oder eine leere Liste mit einer Fehlermeldung.</returns>
    public static async Task<(List<OutlookItem> Items, string? Error)> FetchAsync(
        string clientId, string tenant, int days, bool interactive)
    {
        // Ohne Client-ID ist keine Anmeldung möglich.
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return ([], "Für das neue Outlook fehlt die Client-ID (Einstellungen, siehe README).");
        }
        try
        {
            // Zugriffstoken holen; null bedeutet, dass eine Anmeldung durch den Benutzer nötig ist.
            var token = await GetTokenAsync(clientId.Trim(), string.IsNullOrWhiteSpace(tenant) ? "common" : tenant.Trim(), interactive);
            if (token is null)
            {
                return ([], "Anmeldung nötig: bitte im Menü „Outlook jetzt abgleichen“ wählen.");
            }
            return (await ReadEventsAsync(token, days), null);
        }
        // Fehler bei der Anmeldung (falsche Client-ID, abgebrochen, keine Berechtigung ...).
        catch (MsalException ex)
        {
            return ([], "Anmeldung fehlgeschlagen: " + ex.Message);
        }
        // Netzwerkfehler oder Fehlerantwort von Microsoft Graph.
        catch (HttpRequestException ex)
        {
            return ([], "Microsoft Graph nicht erreichbar: " + ex.Message);
        }
    }

    /// <summary>
    /// Besorgt ein Zugriffstoken: zuerst still aus dem gespeicherten Konto,
    /// danach (wenn erlaubt) über das interaktive Anmeldefenster.
    /// </summary>
    private static async Task<string?> GetTokenAsync(string clientId, string tenant, bool interactive)
    {
        var key = clientId + "|" + tenant;
        if (_app is null || _appKey != key)
        {
            // Öffentliche Client-Anwendung (Desktop). Die Umleitungsadresse „localhost“ fängt die Anmeldeantwort lokal ab.
            _app = PublicClientApplicationBuilder.Create(clientId)
                .WithAuthority(AzureCloudInstance.AzurePublic, tenant)
                .WithRedirectUri("http://localhost")
                .Build();
            _appKey = key;
            AttachCache(_app.UserTokenCache);
        }

        // Gibt es ein früher angemeldetes Konto, wird zuerst ohne Rückfrage versucht, ein Token zu erneuern.
        var account = (await _app.GetAccountsAsync()).FirstOrDefault();
        if (account != null)
        {
            try
            {
                return (await _app.AcquireTokenSilent(Scopes, account).ExecuteAsync()).AccessToken;
            }
            catch (MsalUiRequiredException)
            {
                // fällt auf die interaktive Anmeldung zurück
            }
        }
        // Im Hintergrund (Zeitgeber) darf kein Anmeldefenster aufgehen.
        if (!interactive)
        {
            return null;
        }
        // Interaktive Anmeldung im Browser.
        return (await _app.AcquireTokenInteractive(Scopes).ExecuteAsync()).AccessToken;
    }

    /// <summary>Hält die Anmeldung zwischen Starts, verschlüsselt für den aktuellen Windows-Benutzer.</summary>
    private static void AttachCache(ITokenCache cache)
    {
        // Der Token-Cache liegt im Datenordner. Er ist per DPAPI nur für den aktuellen Windows-Benutzer lesbar.
        var file = Path.Combine(Storage.DataDir, "graph.cache");
        // Vor jedem Zugriff den Cache aus der Datei laden.
        cache.SetBeforeAccess(args =>
        {
            if (File.Exists(file))
            {
                try
                {
                    args.TokenCache.DeserializeMsalV3(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser));
                }
                catch (CryptographicException)
                {
                    // unbrauchbarer Cache: ignorieren, es wird neu angemeldet
                }
            }
        });
        // Nach jedem Zugriff den Cache speichern, falls sich etwas geändert hat.
        cache.SetAfterAccess(args =>
        {
            if (args.HasStateChanged)
            {
                Directory.CreateDirectory(Storage.DataDir);
                File.WriteAllBytes(file, ProtectedData.Protect(args.TokenCache.SerializeMsalV3(), null, DataProtectionScope.CurrentUser));
            }
        });
    }

    /// <summary>Liest die Termine von heute bis zum Ende des Zeitraums per Graph-Abfrage „calendarView“.</summary>
    private static async Task<List<OutlookItem>> ReadEventsAsync(string token, int days)
    {
        var from = DateTime.Today;
        var to = DateTime.Today.AddDays(Math.Max(1, days));
        // Abfrage nur der nötigen Felder (id, subject, start, isAllDay); höchstens 100 Termine pro Seite.
        // calendarView löst Serientermine in einzelne Termine auf.
        var url = "https://graph.microsoft.com/v1.0/me/calendarView"
            + $"?startDateTime={from:yyyy-MM-ddTHH:mm:ss}&endDateTime={to:yyyy-MM-ddTHH:mm:ss}"
            + "&$select=id,subject,start,isAllDay&$orderby=start/dateTime&$top=100";
        var result = new List<OutlookItem>();

        // Alle Seiten abrufen: Graph liefert bei vielen Terminen einen Link auf die nächste Seite (@odata.nextLink).
        while (url != null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            // Das Zugriffstoken weist uns gegenüber Graph aus.
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            // Zeiten in der lokalen Zeitzone liefern lassen (Windows-Zeitzonen-Name).
            request.Headers.Add("Prefer", $"outlook.timezone=\"{TimeZoneInfo.Local.Id}\"");
            using var response = await Http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            // Fehlerantworten (z. B. 401 abgelaufen, 403 keine Berechtigung) als Ausnahme melden; FetchAsync zeigt den Text an.
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"{(int)response.StatusCode} {response.ReasonPhrase}");
            }

            using var doc = JsonDocument.Parse(body);
            foreach (var e in doc.RootElement.GetProperty("value").EnumerateArray())
            {
                // Ganztägige Termine haben keine Uhrzeit und lösen keinen Alarm aus.
                if (e.TryGetProperty("isAllDay", out var allDay) && allDay.GetBoolean())
                {
                    continue;
                }
                // Startzeit ohne Zeitzonenangabe: Dank der Prefer-Kopfzeile oben ist sie bereits die lokale Zeit.
                var start = DateTime.Parse(e.GetProperty("start").GetProperty("dateTime").GetString()!,
                    CultureInfo.InvariantCulture, DateTimeStyles.None);
                // Betreff, oder ein Ersatztext, wenn er fehlt oder leer ist.
                var subject = e.TryGetProperty("subject", out var s) && s.GetString() is { Length: > 0 } text
                    ? text : "(ohne Betreff)";
                // Die Id enthält die Startzeit, damit einzelne Termine einer Serie unterscheidbar bleiben.
                result.Add(new OutlookItem(e.GetProperty("id").GetString() + "|" + start.ToString("yyyyMMddHHmm"), start, subject));
            }
            // Nächste Seite, oder null, wenn es keine mehr gibt (beendet die Schleife).
            url = doc.RootElement.TryGetProperty("@odata.nextLink", out var next) ? next.GetString() : null;
        }
        return result;
    }
}
