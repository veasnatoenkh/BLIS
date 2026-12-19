using System.Security.Claims;
using BLIS.Web.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;
using QRCoder;

namespace BLIS.Web.Services;

public interface ICurrentUser
{
    string UserName { get; }
}

/// <summary>Resolves the signed-in user from the HTTP request or the Blazor circuit.</summary>
public class CurrentUser(IHttpContextAccessor http, IServiceProvider sp) : ICurrentUser
{
    public string UserName
    {
        get
        {
            try
            {
                var auth = sp.GetService<AuthenticationStateProvider>();
                if (auth != null)
                {
                    var t = auth.GetAuthenticationStateAsync();
                    if (t.IsCompleted && t.Result.User.Identity?.IsAuthenticated == true)
                        return t.Result.User.Identity!.Name ?? "unknown";
                }
            }
            catch { /* not in a circuit */ }
            var name = http.HttpContext?.User.Identity?.Name;
            return string.IsNullOrEmpty(name) ? "system" : name;
        }
    }
}

/// <summary>Key/value settings stored in the database (editable from the Settings page).</summary>
public class SettingsService(IDbContextFactory<AppDbContext> factory)
{
    public const string SchoolName = "School.Name";
    public const string SchoolNameKh = "School.NameKh";
    public const string SchoolAddress = "School.Address";
    public const string SchoolPhone = "School.Phone";
    public const string SchoolLogo = "School.Logo";
    public const string DefaultLogo = "/images/logo.png";
    public const string PaymentQr = "School.PaymentQr";
    public const string DefaultPaymentQr = "/images/khqr.jpg";
    public const string Currency = "School.Currency";
    public const string TelegramToken = "Telegram.BotToken";
    public const string TelegramChatId = "Telegram.ChatId";
    public const string TelegramNotifyEnrollment = "Telegram.NotifyEnrollment";
    public const string TelegramNotifyPayment = "Telegram.NotifyPayment";
    public const string TelegramNotifyAbsence = "Telegram.NotifyAbsence";
    public const string TelegramNotifyFees = "Telegram.NotifyFees";
    public const string TelegramChatEnrollment = "Telegram.ChatId.Enrollment";
    public const string TelegramChatPayment = "Telegram.ChatId.Payment";
    public const string TelegramChatUnpaid = "Telegram.ChatId.Unpaid";
    public const string TelegramChatAbsence = "Telegram.ChatId.Absence";
    public const string TelegramChatFinance = "Telegram.ChatId.Finance";
    public const string TelegramNotifyDailyAbsence = "Telegram.NotifyDailyAbsence";
    public const string TelegramNotifyMonthlyFinance = "Telegram.NotifyMonthlyFinance";
    public const string AbsenceThreshold = "Telegram.AbsenceThreshold";
    public const string FeeReminderDays = "Telegram.FeeReminderDays";
    public const string DriveClientId = "Drive.ClientId";
    public const string DriveClientSecret = "Drive.ClientSecret";
    public const string DriveRefreshToken = "Drive.RefreshToken";
    public const string DriveFolderId = "Drive.FolderId";
    public const string DriveDaily = "Drive.DailyExport";
    public const string DriveMonthly = "Drive.MonthlyExport";
    public const string DrivePostToTelegram = "Drive.PostLinkToTelegram";
    public const string BackupDaily = "Backup.Daily";
    public const string BackupKeepDays = "Backup.KeepDays";
    public const string JobHour = "Jobs.Hour";

    public async Task<string> GetAsync(string key, string def = "")
    {
        await using var db = await factory.CreateDbContextAsync();
        var s = await db.Settings.AsNoTracking().FirstOrDefaultAsync(x => x.Key == key);
        return s?.Value ?? def;
    }

    public async Task<bool> GetBoolAsync(string key, bool def = false)
        => bool.TryParse(await GetAsync(key, def.ToString()), out var b) ? b : def;

    public async Task<int> GetIntAsync(string key, int def)
        => int.TryParse(await GetAsync(key, def.ToString()), out var i) ? i : def;

    public async Task<Dictionary<string, string>> GetAllAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Settings.AsNoTracking().ToDictionaryAsync(x => x.Key, x => x.Value);
    }

    public async Task SetAsync(string key, string value)
    {
        await using var db = await factory.CreateDbContextAsync();
        var s = await db.Settings.FirstOrDefaultAsync(x => x.Key == key);
        if (s == null) db.Settings.Add(new AppSetting { Key = key, Value = value ?? "" });
        else if (s.Value != value) s.Value = value ?? "";
        await db.SaveChangesAsync();
    }

    public async Task SetManyAsync(Dictionary<string, string> values)
    {
        await using var db = await factory.CreateDbContextAsync();
        var existing = await db.Settings.ToDictionaryAsync(x => x.Key);
        foreach (var (k, v) in values)
        {
            if (existing.TryGetValue(k, out var s)) { if (s.Value != v) s.Value = v ?? ""; }
            else db.Settings.Add(new AppSetting { Key = k, Value = v ?? "" });
        }
        await db.SaveChangesAsync();
    }
}

public class QrService
{
    public string ToDataUrl(string text, int pixels = 10)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(pixels);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }
}

/// <summary>Generates sequential codes such as student IDs, receipt and certificate numbers.</summary>
public class NumberService(IDbContextFactory<AppDbContext> factory)
{
    public async Task<string> NextStudentCodeAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var prefix = $"BL{DateTime.Today:yy}";
        var codes = await db.Students.Where(s => s.StudentCode.StartsWith(prefix)).Select(s => s.StudentCode).ToListAsync();
        var max = codes.Select(c => int.TryParse(c[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"{prefix}{max + 1:0000}";
    }

    public async Task<string> NextReceiptNoAsync(AppDbContext db)
    {
        var prefix = $"RC{DateTime.Today:yyMM}";
        var codes = await db.Payments.Where(s => s.ReceiptNo.StartsWith(prefix)).Select(s => s.ReceiptNo).ToListAsync();
        var max = codes.Select(c => int.TryParse(c[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"{prefix}{max + 1:0000}";
    }

    public async Task<string> NextCertificateNoAsync(AppDbContext db)
    {
        var prefix = $"CERT{DateTime.Today:yy}";
        var codes = await db.CourseEnrollments.Where(s => s.CertificateNo != null && s.CertificateNo.StartsWith(prefix)).Select(s => s.CertificateNo!).ToListAsync();
        var max = codes.Select(c => int.TryParse(c[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"{prefix}{max + 1:0000}";
    }
}

/// <summary>Browser helpers: file download, local storage, print.</summary>
public class BrowserService(IJSRuntime js)
{
    public async Task DownloadAsync(string fileName, byte[] bytes, string contentType = "application/octet-stream")
    {
        using var stream = new MemoryStream(bytes);
        using var streamRef = new DotNetStreamReference(stream);
        await js.InvokeVoidAsync("blis.downloadFile", fileName, contentType, streamRef);
    }

    public ValueTask<string?> GetAsync(string key) => js.InvokeAsync<string?>("blis.getItem", key);
    public ValueTask SetAsync(string key, string value) => js.InvokeVoidAsync("blis.setItem", key, value);
    public ValueTask PrintAsync() => js.InvokeVoidAsync("window.print");
    public ValueTask OpenAsync(string url) => js.InvokeVoidAsync("open", url, "_blank");
}

public class FileStorageService(IWebHostEnvironment env, IConfiguration config)
{
    /// <summary>Root folder for uploaded files, served at /uploads. Configurable via Storage:UploadsDirectory.</summary>
    public string UploadsRoot
    {
        get
        {
            var dir = config["Storage:UploadsDirectory"];
            return string.IsNullOrWhiteSpace(dir) ? Path.Combine(env.WebRootPath, "uploads") : dir;
        }
    }

    public async Task<string> SaveAsync(Stream data, string folder, string extension)
    {
        var dir = Path.Combine(UploadsRoot, folder);
        Directory.CreateDirectory(dir);
        var name = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        await using var fs = File.Create(Path.Combine(dir, name));
        await data.CopyToAsync(fs);
        return $"/uploads/{folder}/{name}";
    }
}

public static class ClaimsExtensions
{
    public static int? TeacherId(this ClaimsPrincipal user)
        => int.TryParse(user.FindFirst("TeacherId")?.Value, out var id) ? id : null;
}
