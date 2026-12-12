namespace PokazTiney.Api.Services;

public interface IEmailSender
{
    Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct);
}
