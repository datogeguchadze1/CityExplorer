using System.Text;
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
builder.Services.AddProblemDetails();

// ---- database ----
builder.Services.AddDbContext<LanternDbContext>((sp, options) =>
    options.UseSqlServer(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));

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
builder.Services.AddHostedService<RetentionWorker>();

// ---- proof photos: storage, the check, and the service that ties them together ----
builder.Services.AddOptions<VerificationOptions>().Bind(builder.Configuration.GetSection("Verification"));
builder.Services.AddSingleton<IPhotoStore, LocalDiskPhotoStore>();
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
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<LanternDbContext>().Database.Migrate();
}

// Unexpected errors become a clean 500 (ProblemDetails), but a request the client got wrong
// (bad number in the query string, malformed JSON) stays a 400.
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

app.MapAuthEndpoints();
app.MapMeEndpoints();
app.MapQuestEndpoints();
app.MapSubmissionEndpoints();
app.MapAdminEndpoints();
app.MapLeaderboardEndpoints();
app.MapTourEndpoints();

app.Run();

// Lets the integration tests reference the app via WebApplicationFactory<Program>.
public partial class Program;
