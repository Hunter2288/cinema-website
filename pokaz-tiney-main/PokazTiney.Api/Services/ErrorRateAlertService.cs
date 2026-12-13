namespace PokazTiney.Api.Services;

public sealed class ErrorRateAlertService(
    ErrorRateMonitor monitor,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<ErrorRateAlertService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!monitor.TryStartAlert(out var snapshot)) continue;

            var recipient = configuration["Monitoring:AlertEmail"];
            if (string.IsNullOrWhiteSpace(recipient))
            {
                logger.LogWarning("The 5xx error rate is {ErrorRate:P2} ({FailedRequests}/{TotalRequests}) over five minutes, but Monitoring:AlertEmail is not configured.",
                    snapshot.ErrorRate, snapshot.FailedRequests, snapshot.TotalRequests);
                monitor.RetryAlert();
                continue;
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
            var subject = "Pokaz Tinei API: підвищена частка помилок 5xx";
            var body = $"<p>Частка відповідей 5xx за останні 5 хвилин перевищила 1%.</p><p>Помилок: {snapshot.FailedRequests} з {snapshot.TotalRequests} запитів ({snapshot.ErrorRate:P2}).</p>";

            if (await sender.SendAsync(recipient.Trim(), subject, body, stoppingToken))
                logger.LogWarning("A 5xx error-rate alert was queued for {AlertRecipient}; observed {ErrorRate:P2} ({FailedRequests}/{TotalRequests}).",
                    recipient.Trim(), snapshot.ErrorRate, snapshot.FailedRequests, snapshot.TotalRequests);
            else
            {
                monitor.RetryAlert();
                logger.LogError("Could not queue the 5xx error-rate alert for {AlertRecipient}.", recipient.Trim());
            }
        }
    }
}
