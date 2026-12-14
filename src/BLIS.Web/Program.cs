using System.Security.Claims;
using BLIS.Web.Components;
using BLIS.Web.Data;
using BLIS.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MudBlazor.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Database ----------
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var conn = builder.Configuration.GetConnectionString(provider) ?? "Data Source=blis.db";
builder.Services.AddDbContextFactory<AppDbContext>(o =>
{
    if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        o.UseSqlServer(conn, x => x.MigrationsAssembly("BLIS.Web"));
    else
        o.UseSqlite(conn);
}, ServiceLifetime.Scoped);

// ---------- Identity ----------
builder.Services.AddIdentity<AppUser, IdentityRole>(o =>
    {
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.Password.RequiredLength = 6;
        o.Lockout.MaxFailedAccessAttempts = 10;
        o.User.RequireUniqueEmail = false;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<AppClaimsFactory>();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/account/login";
    o.AccessDeniedPath = "/account/denied";
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
    o.SlidingExpiration = true;
});
builder.Services.AddAuthorization();

// ---------- Production hosting (VPS behind a reverse proxy) ----------
// Keep login cookies valid across restarts/updates by storing the encryption keys on the data volume.
var keysDir = builder.Configuration["DataProtection:KeysDirectory"];
if (!string.IsNullOrWhiteSpace(keysDir))
    builder.Services.AddDataProtection().SetApplicationName("BLIS").PersistKeysToFileSystem(new DirectoryInfo(keysDir));
// Trust X-Forwarded-Proto/For from the reverse proxy (Caddy) so HTTPS redirects and OAuth callbacks use https.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddCascadingAuthenticationState();

// ---------- UI ----------
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices(c =>
{
    c.SnackbarConfiguration.PositionClass = MudBlazor.Defaults.Classes.Position.BottomRight;
    c.SnackbarConfiguration.VisibleStateDuration = 3000;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient();

// ---------- App services ----------
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<LangService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<BrowserService>();
builder.Services.AddScoped<NumberService>();
builder.Services.AddScoped<ExcelService>();
builder.Services.AddScoped<AttendanceSheetService>();
builder.Services.AddScoped<FinanceService>();
builder.Services.AddScoped<TelegramService>();
builder.Services.AddScoped<GoogleDriveService>();
builder.Services.AddScoped<DriveExportService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddScoped<RankingService>();
builder.Services.AddScoped<CheckInService>();
builder.Services.AddSingleton<QrService>();
builder.Services.AddSingleton<FileStorageService>();
builder.Services.AddHostedService<SchedulerService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, app.Configuration.GetValue("Seed:DemoData", false));

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/account/error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
// Uploaded photos/logos may live outside wwwroot (e.g. on the VPS data volume).
var uploadsRoot = app.Services.GetRequiredService<FileStorageService>().UploadsRoot;
var defaultUploads = Path.Combine(app.Environment.WebRootPath, "uploads");
if (!Path.GetFullPath(uploadsRoot).Equals(Path.GetFullPath(defaultUploads), StringComparison.Ordinal))
{
    Directory.CreateDirectory(uploadsRoot);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot),
        RequestPath = "/uploads"
    });
}
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// ---------- Account endpoints (cookie sign-in must happen over HTTP) ----------
app.MapPost("/account/login", async ([FromForm] string username, [FromForm] string password, [FromForm] string? returnUrl,
    SignInManager<AppUser> signIn, UserManager<AppUser> users) =>
{
    var user = await users.FindByNameAsync(username ?? "");
    if (user is { IsActive: true })
    {
        var res = await signIn.PasswordSignInAsync(user, password ?? "", isPersistent: true, lockoutOnFailure: true);
        if (res.Succeeded)
            return Results.LocalRedirect(string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') ? "/" : returnUrl);
    }
    return Results.LocalRedirect($"/account/login?error=1&returnUrl={Uri.EscapeDataString(returnUrl ?? "/")}");
});

app.MapPost("/account/logout", async (SignInManager<AppUser> signIn) =>
{
    await signIn.SignOutAsync();
    return Results.LocalRedirect("/account/login");
});

// Google Drive OAuth callback
app.MapGet("/google/callback", async (string? code, HttpContext ctx, GoogleDriveService drive) =>
{
    if (string.IsNullOrEmpty(code)) return Results.LocalRedirect("/settings?drive=fail");
    var redirect = $"{ctx.Request.Scheme}://{ctx.Request.Host}/google/callback";
    var ok = await drive.CompleteAuthorizationAsync(code, redirect);
    return Results.LocalRedirect(ok ? "/settings?drive=ok" : "/settings?drive=fail");
}).RequireAuthorization(p => p.RequireRole(Roles.Admin));

// Backup download
app.MapGet("/backups/{name}", (string name, BackupService backup) =>
{
    var safe = Path.GetFileName(name);
    var path = Path.Combine(backup.BackupDir, safe);
    return File.Exists(path) ? Results.File(path, "application/octet-stream", safe) : Results.NotFound();
}).RequireAuthorization(p => p.RequireRole(Roles.Admin));

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

/// <summary>Adds the TeacherId and FullName claims to the signed-in user.</summary>
public class AppClaimsFactory(UserManager<AppUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser, IdentityRole>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var id = await base.GenerateClaimsAsync(user);
        id.AddClaim(new Claim("FullName", user.FullName ?? user.UserName ?? ""));
        if (user.TeacherId != null) id.AddClaim(new Claim("TeacherId", user.TeacherId.Value.ToString()));
        return id;
    }
}
