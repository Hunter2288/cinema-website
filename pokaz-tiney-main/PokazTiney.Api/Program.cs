using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using PokazTiney.Api.Data;
using PokazTiney.Api.Security;
using PokazTiney.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddDataProtection();
builder.Services.AddSingleton<AccessTokenService>();
builder.Services.AddScoped<IEmailSender, QueuedEmailSender>();
builder.Services.Configure<LiqPayOptions>(builder.Configuration.GetSection("Payments:LiqPay"));
builder.Services.AddHttpClient<IRefundGateway, LiqPayRefundGateway>(client => client.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddScoped<IOrderPaymentGateway, UnavailableOrderPaymentGateway>();
builder.Services.AddScoped<SmtpEmailSender>();
builder.Services.AddHostedService<EmailOutboxWorker>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("password-reset", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});
builder.Services.AddAuthentication(AccessTokenAuthenticationHandler.SchemeName)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, AccessTokenAuthenticationHandler>(
        AccessTokenAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddPokazTineyAuthorization();
builder.Services.AddHostedService<TicketHoldExpirationService>();
builder.Services.AddSingleton<ErrorRateMonitor>();
builder.Services.AddHostedService<ErrorRateAlertService>();

var connectionString = builder.Configuration.GetConnectionString("Default");
var isStaging = builder.Environment.IsStaging();
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (isStaging)
        options.UseSqlite(connectionString)
            .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning))
            .ReplaceService<IMigrationsSqlGenerator, StagingSqliteMigrationsSqlGenerator>();
    else
        options.UseSqlServer(connectionString);
});


var configuredOrigins = builder.Configuration["ALLOWED_ORIGINS"];
var allowedOrigins = string.IsNullOrWhiteSpace(configuredOrigins)
    ? builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>()
    : configuredOrigins.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
allowedOrigins = allowedOrigins.Select(origin => origin.Trim()).Where(origin => origin.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
if (allowedOrigins.Any(origin => origin == "*"
    || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
    || !string.Equals(origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal)
    || !string.IsNullOrEmpty(uri.Query)
    || !string.IsNullOrEmpty(uri.Fragment)))
    throw new InvalidOperationException("ALLOWED_ORIGINS must be comma-separated explicit HTTP or HTTPS origins without trailing slashes, paths, wildcards, or whitespace.");
var allowedOriginSet = allowedOrigins.ToHashSet(StringComparer.Ordinal);

builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .SetIsOriginAllowed(origin => allowedOriginSet.Contains(origin)
        || (Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttp && uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)))
    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
    .WithHeaders("Content-Type", "Authorization")));

var app = builder.Build();

// Keep CORS outside exception handling so all generated error responses retain CORS headers.
app.UseCors();
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    if (exception is not null)
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ApiExceptionHandler")
            .LogError(exception, "Unhandled API request failed.");
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
    {
        Status = StatusCodes.Status500InternalServerError,
        Title = "Не вдалося обробити запит. Спробуйте ще раз пізніше."
    });
}));

if (app.Environment.IsStaging())
{
    var sqliteConnection = new SqliteConnectionStringBuilder(connectionString);
    var databaseDirectory = Path.GetDirectoryName(sqliteConnection.DataSource);
    if (!string.IsNullOrWhiteSpace(databaseDirectory))
        Directory.CreateDirectory(databaseDirectory);

    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await StagingDataSeeder.SeedStagingDataAsync(db, builder.Configuration);
}

await AdminAccountBootstrapper.EnsureAsync(app.Services, builder.Configuration, app.Logger);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Environment.IsProduction())
    app.UseHsts();

app.UseHttpsRedirection();

app.UseRouting();
app.UseMiddleware<ErrorRateMonitoringMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", async (AppDbContext db, ILoggerFactory loggerFactory, CancellationToken ct) =>
{
    var logger = loggerFactory.CreateLogger("HealthCheck");
    try
    {
        if (await db.Database.CanConnectAsync(ct))
            return Results.Ok(new { status = "healthy", database = "healthy" });
    }
    catch (Exception exception)
    {
        logger.LogError("Database health check failed with {ErrorType}.", exception.GetType().Name);
    }

    return Results.Json(new { status = "unhealthy", database = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();
app.MapControllers();
app.Run();
