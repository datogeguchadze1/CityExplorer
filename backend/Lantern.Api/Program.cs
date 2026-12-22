using System.Text;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Azure.Storage.Blobs;
using Lantern.Api.Auth;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Endpoints;
using Lantern.Api.Services;
using Lantern.Api.Services.Email;
using Lantern.Api.Services.Photos;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// NOTE: settings are read lazily (inside option/DbContext callbacks) rather than here, so that
// configuration supplied later (user secrets, environment, test overrides) is always honoured.

builder.Services.AddOpenApi();

// ---- running behind proxies: honour their X-Forwarded-* headers (real client IP, https) ----
// Production: browser -> Vercel (forwards /api) -> Render -> this app, so Hosting:ForwardLimit is 2 there.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // The proxies' addresses are not fixed, so trust the configured number of hops.
    options.ForwardLimit = builder.Configuration.GetValue("Hosting:ForwardLimit", 1);
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Only compress the static website files: never the JSON API (compressing secrets next to attacker-chosen text invites BREACH).
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = ["text/html", "text/css", "text/javascript", "application/javascript", "image/svg+xml", "application/manifest+json"];
});

// ---- the keys behind email links live in the database (so links work after a restart / on a second server) ----
builder.Services.AddDataProtection().SetApplicationName("Lantern").PersistKeysToDbContext<LanternDbContext>();

// ---- logs and metrics in Azure Application Insights, when its connection string is set ----
if (!string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
    builder.Services.AddOpenTelemetry().UseAzureMonitor();
builder.Services.AddProblemDetails();

// ---- database: PostgreSQL (Docker locally, Supabase in production) ----
// Every table lives in the "lantern" schema, never "public": Supabase's Data API publishes the "public" schema to anyone
// holding the project's anon key, and these tables (password hashes, sessions, GPS) must only be reachable through this API.
builder.Services.AddDbContext<LanternDbContext>((sp, options) =>
    options.UseNpgsql(
        PostgresConnection.Normalize(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")),
        npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", LanternDbContext.Schema)));

// ---- accounts (Identity core: users + password hashing + lockout, no cookies/UI) ----
builder.Services
    .AddIdentityCore<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 6; // matches the sign-up form hint
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<LanternDbContext>()
    .AddDefaultTokenProviders(); // email confirmation and password reset links

// ---- email: SMTP when configured, otherwise the message is only written to the log ----
builder.Services.AddOptions<SmtpOptions>().Bind(builder.Configuration.GetSection("Email:Smtp"));
builder.Services.AddSingleton<IEmailSender>(sp =>
    string.IsNullOrWhiteSpace(sp.GetRequiredService<IOptions<SmtpOptions>>().Value.Host)
        ? ActivatorUtilities.CreateInstance<LoggingEmailSender>(sp)
        : ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp));
builder.Services.AddScoped<AccountMailer>();

builder.Services.AddScoped<RoleService>();

// ---- game services ----
builder.Services.TryAddSingleton(TimeProvider.System); // tests replace this to control "today"
builder.Services.AddScoped<QuestService>();
builder.Services.AddScoped<InviteService>();
builder.Services.AddScoped<LeaderboardService>();
builder.Services.AddScoped<ContentSeeder>();
builder.Services.AddScoped<RefreshService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddOptions<RetentionOptions>().Bind(builder.Configuration.GetSection("Retention"));
builder.Services.AddScoped<RetentionJob>();
builder.Services.AddSingleton<RetentionTrigger>();
builder.Services.AddHostedService<RetentionWorker>();

// ---- proof photos: storage, the check, and the service that ties them together ----
builder.Services.AddOptions<VerificationOptions>().Bind(builder.Configuration.GetSection("Verification"));
builder.Services.AddSingleton<IPhotoStore>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var provider = config["Storage:Provider"];
    if (string.Equals(provider, "Supabase", StringComparison.OrdinalIgnoreCase))
        return new SupabasePhotoStore(
            // One long-lived client (the store is a singleton); recycling connections keeps DNS changes visible.
            new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(60) },
            config.GetSection("Storage:Supabase").Get<SupabaseStorageOptions>() ?? new SupabaseStorageOptions());
    if (!string.Equals(provider, "AzureBlob", StringComparison.OrdinalIgnoreCase))
        return ActivatorUtilities.CreateInstance<LocalDiskPhotoStore>(sp); // development: a folder on disk

    var blob = config.GetSection("Storage:Blob");
    var service = !string.IsNullOrWhiteSpace(blob["ConnectionString"])
        ? new BlobServiceClient(blob["ConnectionString"])
        : new BlobServiceClient(
            new Uri($"https://{blob["Account"] ?? throw new InvalidOperationException("Storage:Blob:Account is not set.")}.blob.core.windows.net"),
            new DefaultAzureCredential()); // the app's managed identity
    return new AzureBlobPhotoStore(service.GetBlobContainerClient(blob["Container"] ?? "photos"));
});
builder.Services.AddSingleton<IPhotoVerifier>(sp =>
{
    var key = sp.GetRequiredService<IConfiguration>()["Anthropic:ApiKey"];
    var options = sp.GetRequiredService<IOptions<VerificationOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(key))
        return new AnthropicPhotoVerifier(key, options, sp.GetRequiredService<ILogger<AnthropicPhotoVerifier>>());
    // No AI key: accept on GPS alone only if that was switched on (development); otherwise refuse, never wave photos through.
    return options.AllowGpsOnly ? new GpsOnlyPhotoVerifier() : new UnconfiguredPhotoVerifier();
});
builder.Services.AddScoped<SubmissionService>();

// ---- a player can only send so many photos per hour ----
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Sign-up, sign-in and the email links: per client address, so guessing or mail-bombing is slowed down.
    options.AddPolicy(AuthEndpoints.AuthRateLimitPolicy, http =>
    {
        var limit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimit:AuthPerMinute", 20);
        return RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "anonymous", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });
    options.AddPolicy(SubmissionEndpoints.RateLimitPolicy, http =>
    {
        var limit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimit:SubmitPerHour", 20);
        var key = http.User.GetUserId()?.ToString() ?? http.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromHours(1),
            QueueLimit = 0,
        });
    });
});
builder.Services.AddHttpClient<OsmImporter>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("LanternApp/1.0 (place import)"); // Overpass asks for a real User-Agent
});

// ---- JWT ----
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection("Jwt"))
    .Validate(
        o => Encoding.UTF8.GetByteCount(o.Key) >= JwtOptions.MinKeyBytes,
        "Jwt:Key must be set to at least 32 bytes. In development run: dotnet user-secrets set \"Jwt:Key\" \"<random text, 32+ characters>\"")
    .ValidateOnStart();
builder.Services.AddSingleton<JwtTokenService>();

// JwtBearer is the DEFAULT scheme so unauthenticated API calls get 401 (not a redirect to a login page).
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer()
    // Short-lived cookie used only while Google redirects the player back to us.
    .AddCookie(AuthEndpoints.ExternalScheme, options =>
    {
        options.Cookie.Name = "lantern.external";
        options.Cookie.SameSite = SameSiteMode.Lax; // Google returns with a top-level GET, which Lax allows
        options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddGoogle(AuthEndpoints.GoogleScheme, options =>
    {
        options.SignInScheme = AuthEndpoints.ExternalScheme;
        options.CallbackPath = "/signin-google";
        // Google returns the player with a top-level GET, which SameSite=Lax allows. The default (None + Secure)
        // is dropped by some browsers over plain http, which would break sign-in with "Correlation failed".
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        // Placeholders so the handler can always be created; real values are applied below when configured.
        // /api/auth/google refuses to start the flow while the real ClientId is missing.
        options.ClientId = "not-configured";
        options.ClientSecret = "not-configured";
    });

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<Microsoft.Extensions.Options.IOptions<JwtOptions>>((options, jwt) =>
    {
        options.MapInboundClaims = false; // keep claim names like "sub" as they are
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Value.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Value.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "sub",
            RoleClaimType = JwtTokenService.RoleClaim, // makes RequireRole("Admin") and IsInRole work
        };
    });

builder.Services.AddOptions<GoogleOptions>(AuthEndpoints.GoogleScheme)
    .Configure<IConfiguration>((options, config) =>
    {
        var clientId = config["Authentication:Google:ClientId"];
        var clientSecret = config["Authentication:Google:ClientSecret"];
        if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret)) return;
        options.ClientId = clientId;
        options.ClientSecret = clientSecret;
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, policy => policy.RequireRole(Roles.Admin));

// ---- CORS: the browser app calls this API from another origin ----
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>()
    .Configure<IConfiguration>((options, config) =>
    {
        var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
        options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()); // credentials: the refresh cookie travels with these calls
    });

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    // Never let an unreachable database stop the app from starting (the free Azure SQL offer is paused once its monthly
    // allowance is used up). The app comes up, /health/ready says 503, and the update is retried in the background.
    var startupLog = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    bool TryMigrate()
    {
        try
        {
            using var scope = app.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<LanternDbContext>().Database.Migrate();
            return true;
        }
        catch (Exception ex)
        {
            startupLog.LogError(ex, "Could not update the database at startup; will retry");
            return false;
        }
    }

    if (!TryMigrate())
    {
        _ = Task.Run(async () =>
        {
            foreach (var minutes in new[] { 1, 5, 15, 30, 60 })
            {
                await Task.Delay(TimeSpan.FromMinutes(minutes));
                if (TryMigrate()) return;
            }
            while (!TryMigrate()) await Task.Delay(TimeSpan.FromHours(1));
        });
    }
}

// Unexpected errors become a clean 500 (ProblemDetails), but a request the client got wrong
// (bad number in the query string, malformed JSON) stays a 400.
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(self), geolocation=(self), microphone=()";
    await next();
});
app.UseResponseCompression();

// A real player is using the API, so the database is awake anyway: let the daily clean-up run now if it is due.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api")) context.RequestServices.GetRequiredService<RetentionTrigger>().Nudge();
    await next();
});

// The website (built by "npm run build", copied into wwwroot at deploy time) is served by the same app as the API,
// so the browser sees one address: no cross-site cookies, no CORS.
var webRoot = app.Environment.WebRootPath;
var shell = webRoot is null ? null : Path.Combine(webRoot, "_shell.html");
var servesWebsite = shell is not null && File.Exists(shell);
if (servesWebsite)
{
    app.UseStaticFiles(new StaticFileOptions
    {
        OnPrepareResponse = context =>
        {
            // File names under /assets contain a hash of their content, so they can be cached for a year.
            context.Context.Response.Headers.CacheControl =
                context.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache";
        },
    });
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad
        ? bad.StatusCode
        : StatusCodes.Status500InternalServerError,
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

// Digital Asset Links: tells Android that the Lantern app (android/, signed with our key) belongs to this website, so it opens
// full screen without a browser address bar. Served from settings because ASP.NET's file provider hides "dot" folders.
app.MapGet("/.well-known/assetlinks.json", (IConfiguration config) =>
{
    var package = config["Android:PackageName"];
    var fingerprints = config.GetSection("Android:Sha256Fingerprints").Get<string[]>() ?? [];
    if (string.IsNullOrWhiteSpace(package) || fingerprints.Length == 0) return Results.NotFound();
    return Results.Json(new[]
    {
        new
        {
            relation = new[] { "delegate_permission/common.handle_all_urls" },
            target = new { @namespace = "android_app", package_name = package, sha256_cert_fingerprints = fingerprints },
        },
    });
}).AllowAnonymous();
app.MapGet("/health/ready", async (LanternDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ready" })
        : Results.Problem(statusCode: 503, title: "The database is not reachable.")).AllowAnonymous();

app.MapAuthEndpoints();
app.MapMeEndpoints();
app.MapQuestEndpoints();
app.MapSubmissionEndpoints();
app.MapAdminEndpoints();
app.MapLeaderboardEndpoints();
app.MapTourEndpoints();

// An unknown API address is a 404, never the website.
app.Map("/api/{**rest}", () => Results.NotFound()).AllowAnonymous();

if (servesWebsite)
{
    // Any other address is a page of the single-page app (a deep link such as /tour/old-tbilisi, or a reload): hand back the shell.
    app.MapFallback(async context =>
    {
        // Pages have no file extension. A request for a missing file (an old script after a deploy, a typo) must fail, not get HTML.
        if ((!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
            || Path.HasExtension(context.Request.Path.Value))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(shell!);
    }).AllowAnonymous();
}

app.Run();

// Lets the integration tests reference the app via WebApplicationFactory<Program>.
public partial class Program;
