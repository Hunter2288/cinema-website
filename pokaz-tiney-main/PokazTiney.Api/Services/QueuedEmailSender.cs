using PokazTiney.Api.Data;
using PokazTiney.Api.Models;

namespace PokazTiney.Api.Services;

public sealed class QueuedEmailSender : IEmailSender
{
    private readonly AppDbContext _context;
    private readonly ILogger<QueuedEmailSender> _logger;

    public QueuedEmailSender(AppDbContext context, ILogger<QueuedEmailSender> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(recipient) || string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(htmlBody))
            return false;

        _context.EmailOutbox.Add(new EmailOutboxMessage
        {
            Recipient = recipient.Trim(),
            Subject = subject,
            HtmlBody = htmlBody,
            Status = "Pending",
            CreatedAt = DateTime.UtcNow,
            NextAttemptAt = DateTime.UtcNow
        });
        try
        {
            await _context.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Could not queue email for delivery.");
            return false;
        }
    }
}
