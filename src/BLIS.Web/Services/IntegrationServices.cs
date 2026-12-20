using System.Net.Http.Headers;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Drive.v3;
using Google.Apis.Services;

namespace BLIS.Web.Services;

/// <summary>Which Telegram group a message goes to. Each has its own chat id in Settings; an empty one falls back to the main group.</summary>
public enum TelegramGroup { Main, Enrollment, Payment, Unpaid, Absence, Finance }

/// <summary>Sends messages and files to the school's Telegram groups via a bot.</summary>
public class TelegramService(IHttpClientFactory httpFactory, SettingsService settings, ILogger<TelegramService> log)
{
    public static string ChatKey(TelegramGroup g) => g switch
    {
        TelegramGroup.Enrollment => SettingsService.TelegramChatEnrollment,
        TelegramGroup.Payment => SettingsService.TelegramChatPayment,
        TelegramGroup.Unpaid => SettingsService.TelegramChatUnpaid,
        TelegramGroup.Absence => SettingsService.TelegramChatAbsence,
        TelegramGroup.Finance => SettingsService.TelegramChatFinance,
        _ => SettingsService.TelegramChatId
    };

    /// <summary>The chat id for a group: its own one if set, otherwise the main group's.</summary>
    public async Task<string> ChatIdAsync(TelegramGroup g)
    {
        var own = g == TelegramGroup.Main ? "" : (await settings.GetAsync(ChatKey(g))).Trim();
        return own.Length > 0 ? own : (await settings.GetAsync(SettingsService.TelegramChatId)).Trim();
    }

    public async Task<(bool ok, string error)> SendMessageAsync(string html, TelegramGroup group = TelegramGroup.Main)
    {
        var token = await settings.GetAsync(SettingsService.TelegramToken);
        var chat = await ChatIdAsync(group);
        if (string.IsNullOrWhiteSpace(token)) return (false, "Telegram is not configured (Bot token is empty)");
        if (string.IsNullOrWhiteSpace(chat)) return (false, "Chat ID is empty (main group is used for announcements, leave and Drive links)");
        try
        {
            var http = httpFactory.CreateClient();
            var res = await http.PostAsync($"https://api.telegram.org/bot{token}/sendMessage",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["chat_id"] = chat, ["text"] = html, ["parse_mode"] = "HTML", ["disable_web_page_preview"] = "true"
                }));
            var body = await res.Content.ReadAsStringAsync();
            return res.IsSuccessStatusCode ? (true, "") : (false, body);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Telegram send failed");
            return (false, ex.Message);
        }
    }

    public async Task<(bool ok, string error)> SendDocumentAsync(string fileName, byte[] content, string caption, TelegramGroup group = TelegramGroup.Main)
    {
        var token = await settings.GetAsync(SettingsService.TelegramToken);
        var chat = await ChatIdAsync(group);
        if (string.IsNullOrWhiteSpace(token)) return (false, "Telegram is not configured (Bot token is empty)");
        if (string.IsNullOrWhiteSpace(chat)) return (false, "Chat ID is empty (main group is used for announcements, leave and Drive links)");
        try
        {
            var http = httpFactory.CreateClient();
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(chat), "chat_id");
            form.Add(new StringContent(caption), "caption");
            form.Add(new StringContent("HTML"), "parse_mode");
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "document", fileName);
            var res = await http.PostAsync($"https://api.telegram.org/bot{token}/sendDocument", form);
            return res.IsSuccessStatusCode ? (true, "") : (false, await res.Content.ReadAsStringAsync());
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Telegram document failed");
            return (false, ex.Message);
        }
    }

    public static string Esc(string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");
}

/// <summary>
/// Uploads files to Google Drive using OAuth (works with a normal Gmail account).
/// Admin clicks "Connect Google Drive" once in Settings; the refresh token is stored.
/// </summary>
public class GoogleDriveService(SettingsService settings, ILogger<GoogleDriveService> log)
{
    private static readonly string[] Scopes = { DriveService.Scope.DriveFile };

    private async Task<GoogleAuthorizationCodeFlow?> FlowAsync()
    {
        var id = await settings.GetAsync(SettingsService.DriveClientId);
        var secret = await settings.GetAsync(SettingsService.DriveClientSecret);
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secret)) return null;
        return new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = new ClientSecrets { ClientId = id.Trim(), ClientSecret = secret.Trim() },
            Scopes = Scopes,
            Prompt = "consent"
        });
    }

    public async Task<string?> GetAuthorizeUrlAsync(string redirectUri)
    {
        var flow = await FlowAsync();
        if (flow == null) return null;
        var req = flow.CreateAuthorizationCodeRequest(redirectUri);
        return req.Build().AbsoluteUri; // Google flow requests offline access by default
    }

    public async Task<bool> CompleteAuthorizationAsync(string code, string redirectUri)
    {
        var flow = await FlowAsync();
        if (flow == null) return false;
        var token = await flow.ExchangeCodeForTokenAsync("blis", code, redirectUri, CancellationToken.None);
        if (string.IsNullOrEmpty(token.RefreshToken)) return false;
        await settings.SetAsync(SettingsService.DriveRefreshToken, token.RefreshToken);
        return true;
    }

    public async Task<bool> IsConnectedAsync()
        => !string.IsNullOrWhiteSpace(await settings.GetAsync(SettingsService.DriveRefreshToken));

    private async Task<DriveService?> ServiceAsync()
    {
        var flow = await FlowAsync();
        var refresh = await settings.GetAsync(SettingsService.DriveRefreshToken);
        if (flow == null || string.IsNullOrWhiteSpace(refresh)) return null;
        var cred = new UserCredential(flow, "blis", new TokenResponse { RefreshToken = refresh });
        return new DriveService(new BaseClientService.Initializer { HttpClientInitializer = cred, ApplicationName = "BLIS" });
    }

    /// <summary>Uploads a file and returns its web link.</summary>
    public async Task<(bool ok, string linkOrError)> UploadAsync(string fileName, byte[] content, string mime)
    {
        try
        {
            var svc = await ServiceAsync();
            if (svc == null) return (false, "Google Drive is not connected");
            var folder = await settings.GetAsync(SettingsService.DriveFolderId);
            var meta = new Google.Apis.Drive.v3.Data.File { Name = fileName };
            if (!string.IsNullOrWhiteSpace(folder)) meta.Parents = new List<string> { folder.Trim() };
            using var ms = new MemoryStream(content);
            var req = svc.Files.Create(meta, ms, mime);
            req.Fields = "id, webViewLink";
            var progress = await req.UploadAsync();
            if (progress.Exception != null) return (false, progress.Exception.Message);
            return (true, req.ResponseBody?.WebViewLink ?? "");
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Drive upload failed");
            return (false, ex.Message);
        }
    }
}
