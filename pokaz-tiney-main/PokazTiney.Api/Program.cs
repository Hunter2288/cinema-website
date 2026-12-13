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


var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
if (allowedOrigins.Any(origin => origin == "*"
    || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
    || uri.AbsolutePath != "/"
    || !string.IsNullOrEmpty(uri.Query)
    || !string.IsNullOrEmpty(uri.Fragment)))
    throw new InvalidOperationException("Cors:AllowedOrigins must contain only explicit HTTP or HTTPS origins, without paths or wildcards.");

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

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

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Environment.IsProduction())
    app.UseHsts();

app.UseHttpsRedirection();

app.UseCors();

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
