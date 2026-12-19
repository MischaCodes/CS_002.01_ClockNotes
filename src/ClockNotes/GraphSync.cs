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
    private static readonly string[] Scopes = ["Calendars.Read"];
    private static readonly HttpClient Http = new();
    private static IPublicClientApplication? _app;
    private static string _appKey = "";

    public static async Task<(List<OutlookItem> Items, string? Error)> FetchAsync(
        string clientId, string tenant, int days, bool interactive)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return ([], "Für das neue Outlook fehlt die Client-ID (Einstellungen, siehe README).");
        }
        try
        {
            var token = await GetTokenAsync(clientId.Trim(), string.IsNullOrWhiteSpace(tenant) ? "common" : tenant.Trim(), interactive);
            if (token is null)
            {
                return ([], "Anmeldung nötig: bitte im Menü „Outlook jetzt abgleichen“ wählen.");
            }
            return (await ReadEventsAsync(token, days), null);
        }
        catch (MsalException ex)
        {
            return ([], "Anmeldung fehlgeschlagen: " + ex.Message);
        }
        catch (HttpRequestException ex)
        {
            return ([], "Microsoft Graph nicht erreichbar: " + ex.Message);
        }
    }

    private static async Task<string?> GetTokenAsync(string clientId, string tenant, bool interactive)
    {
        var key = clientId + "|" + tenant;
        if (_app is null || _appKey != key)
        {
            _app = PublicClientApplicationBuilder.Create(clientId)
                .WithAuthority(AzureCloudInstance.AzurePublic, tenant)
                .WithRedirectUri("http://localhost")
                .Build();
            _appKey = key;
            AttachCache(_app.UserTokenCache);
        }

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
        if (!interactive)
        {
            return null;
        }
        return (await _app.AcquireTokenInteractive(Scopes).ExecuteAsync()).AccessToken;
    }

    /// <summary>Hält die Anmeldung zwischen Starts, verschlüsselt für den aktuellen Windows-Benutzer.</summary>
    private static void AttachCache(ITokenCache cache)
    {
        var file = Path.Combine(Storage.DataDir, "graph.cache");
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
        cache.SetAfterAccess(args =>
        {
            if (args.HasStateChanged)
            {
                Directory.CreateDirectory(Storage.DataDir);
                File.WriteAllBytes(file, ProtectedData.Protect(args.TokenCache.SerializeMsalV3(), null, DataProtectionScope.CurrentUser));
            }
        });
    }

    private static async Task<List<OutlookItem>> ReadEventsAsync(string token, int days)
    {
        var from = DateTime.Today;
        var to = DateTime.Today.AddDays(Math.Max(1, days));
        var url = "https://graph.microsoft.com/v1.0/me/calendarView"
            + $"?startDateTime={from:yyyy-MM-ddTHH:mm:ss}&endDateTime={to:yyyy-MM-ddTHH:mm:ss}"
            + "&$select=id,subject,start,isAllDay&$orderby=start/dateTime&$top=100";
        var result = new List<OutlookItem>();

        while (url != null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            // Zeiten in der lokalen Zeitzone liefern lassen (Windows-Zeitzonen-Name).
            request.Headers.Add("Prefer", $"outlook.timezone=\"{TimeZoneInfo.Local.Id}\"");
            using var response = await Http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"{(int)response.StatusCode} {response.ReasonPhrase}");
            }

            using var doc = JsonDocument.Parse(body);
            foreach (var e in doc.RootElement.GetProperty("value").EnumerateArray())
            {
                if (e.TryGetProperty("isAllDay", out var allDay) && allDay.GetBoolean())
                {
                    continue;
                }
                var start = DateTime.Parse(e.GetProperty("start").GetProperty("dateTime").GetString()!,
                    CultureInfo.InvariantCulture, DateTimeStyles.None);
                var subject = e.TryGetProperty("subject", out var s) && s.GetString() is { Length: > 0 } text
                    ? text : "(ohne Betreff)";
                result.Add(new OutlookItem(e.GetProperty("id").GetString() + "|" + start.ToString("yyyyMMddHHmm"), start, subject));
            }
            url = doc.RootElement.TryGetProperty("@odata.nextLink", out var next) ? next.GetString() : null;
        }
        return result;
    }
}
