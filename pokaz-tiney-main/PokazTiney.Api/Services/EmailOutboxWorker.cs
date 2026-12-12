using Microsoft.EntityFrameworkCore;
using System.Data;
using PokazTiney.Api.Data;

namespace PokazTiney.Api.Services;

public sealed class EmailOutboxWorker : BackgroundService
{
    private const int MaxAttempts = 6;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailOutboxWorker> _logger;

    public EmailOutboxWorker(IServiceScopeFactory scopeFactory, ILogger<EmailOutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Email outbox processing failed.");
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        List<int> ids;
        await using (var scope = _scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var now = DateTime.UtcNow;
            await db.EmailOutbox.Where(message => message.Status == "Sending"
                    && message.LastAttemptAt < now.AddMinutes(-10))
                .ExecuteUpdateAsync(setters => setters.SetProperty(message => message.Status, "Pending"), ct);

            var batch = await db.EmailOutbox.Where(message => message.Status == "Pending" && message.NextAttemptAt <= now)
                .OrderBy(message => message.CreatedAt).Take(20).ToListAsync(ct);
            foreach (var message in batch)
            {
                message.Status = "Sending";
                message.LastAttemptAt = now;
            }
            await db.SaveChangesAsync(ct);
            ids = batch.Select(message => message.Id).ToList();
            await transaction.CommitAsync(ct);
        }

        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            await DeliverOneAsync(id, ct);
        }
    }

    private async Task DeliverOneAsync(int id, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var smtp = scope.ServiceProvider.GetRequiredService<SmtpEmailSender>();
        var message = await db.EmailOutbox.FirstOrDefaultAsync(item => item.Id == id && item.Status == "Sending", ct);
        if (message is null) return;

        var sent = await smtp.SendAsync(message.Recipient, message.Subject, message.HtmlBody, ct);
        var now = DateTime.UtcNow;
        if (sent)
        {
            message.Status = "Sent";
            message.SentAt = now;
            message.LastError = null;
        }
        else
        {
            message.Attempts++;
            message.LastError = "SMTP delivery failed; see application logs for details.";
            message.Status = message.Attempts >= MaxAttempts ? "Failed" : "Pending";
            var minutes = Math.Min(360, 1 << Math.Min(message.Attempts, 8));
            message.NextAttemptAt = now.AddMinutes(minutes);
            if (message.Status == "Failed")
                _logger.LogError("Email outbox item {OutboxId} reached the retry limit and was marked Failed.", id);
            else
                _logger.LogWarning("Email outbox item {OutboxId} failed and will retry at {NextAttemptAt}.", id, message.NextAttemptAt);
        }

        await db.SaveChangesAsync(ct);
    }
}
