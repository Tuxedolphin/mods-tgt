using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Backend.Controllers;
using Backend.Data;
using Backend.DTOs.Mappings;
using Backend.Exceptions;
using Backend.Hubs;
using Backend.Infrastructure;
using Backend.Models;
using Backend.Services.Auth;
using Backend.Services.Email;
using Backend.Services.Maintenance;
using Backend.Services.NusMods;
using Backend.Services.Optimiser;
using Backend.Services.Profiles;
using Backend.Services.Rooms;
using Backend.Services.Storage;
using Backend.Services.Timetables;
using Backend.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder
    .Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)
        );
    });
builder.Services.AddOpenApi();
builder.Services.AddRouting(options =>
{
    options.LowercaseUrls = true;
    options.LowercaseQueryStrings = true;
});

builder
    .Services.AddSignalR(options => options.AddFilter<RoomHubExceptionFilter>())
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)
        );
    });

// === Settings ===

var appSettings = builder.Configuration.GetSection("App").Get<AppSettings>() ?? new AppSettings();
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
var smtpSettings = builder.Configuration.GetSection("Smtp").Get<SmtpSettings>() ?? new SmtpSettings();

if (builder.Environment.IsDevelopment())
{
    if (string.IsNullOrWhiteSpace(appSettings.DataDirectory))
        appSettings.DataDirectory = Path.Combine(builder.Environment.ContentRootPath, "local-data");

    if (string.IsNullOrEmpty(jwtSettings.SigningKey))
        jwtSettings.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
}

// The deploy rsyncs with --delete, so the data directory has to live elsewhere
if (string.IsNullOrWhiteSpace(appSettings.DataDirectory))
    throw new InvalidOperationException("App:DataDirectory must be set.");
if (string.IsNullOrWhiteSpace(appSettings.PublicApiUrl))
    throw new InvalidOperationException("App:PublicApiUrl must be set.");
if (string.IsNullOrWhiteSpace(appSettings.FrontendUrl))
    throw new InvalidOperationException("App:FrontendUrl must be set.");
if (Encoding.UTF8.GetByteCount(jwtSettings.SigningKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes.");
if (
    !builder.Environment.IsDevelopment()
    && (string.IsNullOrWhiteSpace(smtpSettings.Host) || string.IsNullOrWhiteSpace(smtpSettings.FromAddress))
)
    throw new InvalidOperationException("Smtp:Host and Smtp:FromAddress must be set.");

appSettings.PublicApiUrl = appSettings.PublicApiUrl.TrimEnd('/');
appSettings.FrontendUrl = appSettings.FrontendUrl.TrimEnd('/');

appSettings.DataDirectory = Path.GetFullPath(appSettings.DataDirectory);
Directory.CreateDirectory(appSettings.AvatarDirectory);
Directory.CreateDirectory(appSettings.KeyDirectory);

builder.Services.Configure<AppSettings>(builder.Configuration.GetSection("App"));
builder.Services.PostConfigure<AppSettings>(o =>
{
    o.DataDirectory = appSettings.DataDirectory;
    o.PublicApiUrl = appSettings.PublicApiUrl;
    o.FrontendUrl = appSettings.FrontendUrl;
});
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
builder.Services.PostConfigure<JwtSettings>(o => o.SigningKey = jwtSettings.SigningKey);
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddSingleton(TimeProvider.System);

// === Rate Limiter ===

builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(
        "handle-check",
        httpContext =>
        {
            var key =
                httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous";

            return RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromSeconds(10),
                    QueueLimit = 0,
                }
            );
        }
    );

    options.AddPolicy(
        OptimiserController.RateLimitPolicy,
        httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 6,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }
            )
    );

    void AddPerIpPolicy(string name, int perMinute) =>
        options.AddPolicy(
            name,
            httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = perMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }
                )
        );

    AddPerIpPolicy("auth", appSettings.AuthRequestsPerMinute);
    // Links opened from emails; a larger budget than sign-in because mail scanners open them too
    AddPerIpPolicy("token", appSettings.AuthRequestsPerMinute * 3);
    // Every page load refreshes, and a campus or dorm network puts many students behind one IP,
    // so this budget is far larger than sign-in's. The cookie can't be the key: it changes on every refresh.
    AddPerIpPolicy("refresh", appSettings.AuthRequestsPerMinute * 30);

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
);

// === Exception Handling ===
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// === Database ===

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={appSettings.DatabasePath}")
);

// === Identity ===

builder.Services.AddScoped<IPasswordHasher<AppUser>, SupabaseCompatiblePasswordHasher>();
builder
    .Services.AddIdentityCore<AppUser>(options =>
    {
        options.Password.RequiredLength = 6;
        options.Password.RequiredUniqueChars = 1;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.User.RequireUniqueEmail = true;
        options.User.AllowedUserNameCharacters = string.Empty;

        options.Lockout.AllowedForNewUsers = false;

        options.Tokens.EmailConfirmationTokenProvider = "EmailConfirmation";
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddTokenProvider<EmailConfirmationTokenProvider<AppUser>>("EmailConfirmation");

builder.Services.Configure<DataProtectionTokenProviderOptions>(o =>
    o.TokenLifespan = TimeSpan.FromHours(2)
);
builder.Services.Configure<EmailConfirmationTokenProviderOptions>(o =>
{
    o.Name = "EmailConfirmation";
    o.TokenLifespan = TimeSpan.FromDays(3);
});

builder
    .Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(appSettings.KeyDirectory))
    .SetApplicationName("mod-together");

builder
    .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = TokenService.CreateSigningKey(jwtSettings.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/room"))
                    context.Token = accessToken;

                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var tokens = context.HttpContext.RequestServices.GetRequiredService<ITokenService>();
                var sessionId = context.Principal?.FindFirstValue(ClaimsHelper.SessionIdClaim);

                if (
                    !Guid.TryParse(sessionId, out var id)
                    || !await tokens.IsSessionActiveAsync(id)
                )
                    context.Fail("Session has been revoked.");
            },
        };
    });
builder.Services.AddAuthorization();

// === Email ===

builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());
builder.Services.AddSingleton<EmailThrottle>();
builder.Services.AddHostedService<EmailDispatcher>();
if (string.IsNullOrWhiteSpace(smtpSettings.Host))
    builder.Services.AddSingleton<IEmailService, LoggingEmailService>();
else
    builder.Services.AddSingleton<IEmailService, SmtpEmailService>();

// === Application Services ===

builder.Services.AddScoped<ITimetableService, TimetableService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddMemoryCache(options => options.SizeLimit = 2048);
builder.Services.AddHttpClient<INusModsClient, NusModsClient>(client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["NusMods:BaseUrl"] ?? "https://api.nusmods.com/v2/"
    );
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<LessonCatalogueBuilder>();
builder.Services.AddScoped<OptimiserPreferenceService>();
builder.Services.AddScoped<OptimiserService>();
builder.Services.AddSingleton<SolverModelBuilder>();
builder.Services.AddSingleton<OptimiserGate>();
builder.Services.AddSingleton<IAvatarStorage, LocalAvatarStorage>();
builder.Services.AddSingleton<IAvatarUrlProvider, AvatarUrlProvider>();
builder.Services.AddSingleton<IProfileResponseMapper, ProfileResponseMapper>();
builder.Services.AddSingleton<IRoomTracker, RoomTracker>();
builder.Services.AddSingleton<DatabaseBackup>();
builder.Services.AddHostedService<DatabaseMaintenanceService>();

// === Default setup ===

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (
        (await db.Database.GetAppliedMigrationsAsync()).Any()
        && (await db.Database.GetPendingMigrationsAsync()).Any()
    )
        await app.Services.GetRequiredService<DatabaseBackup>().SnapshotAsync(db, "pre-migrate");

    await db.Database.MigrateAsync();
    await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL;");
}

app.UseForwardedHeaders();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors(b =>
    b.WithOrigins(appSettings.FrontendUrl).AllowAnyHeader().AllowAnyMethod().AllowCredentials()
);

app.UseStaticFiles(
    new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(appSettings.AvatarDirectory),
        RequestPath = AvatarUrlProvider.RequestPath,
        OnPrepareResponse = context =>
            context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable",
    }
);

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHub<RoomHub>("/hubs/room");

app.Run();

public partial class Program;
