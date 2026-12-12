using System.Net;
using System.Net.Mail;

namespace PokazTiney.Api.Services;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken ct)
    {
        var email = _configuration.GetSection("Email");
        var host = email["SmtpHost"];
        var from = email["FromAddress"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
        {
            _logger.LogWarning("Email was not sent because Email:SmtpHost and Email:FromAddress are not configured.");
            return false;
        }

        try
        {
            using var message = new MailMessage(from, recipient, subject, htmlBody) { IsBodyHtml = true };
            using var client = new SmtpClient(host, int.TryParse(email["SmtpPort"], out var port) ? port : 587)
            {
                EnableSsl = !bool.TryParse(email["EnableSsl"], out var ssl) || ssl,
                Credentials = string.IsNullOrWhiteSpace(email["SmtpUsername"])
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(email["SmtpUsername"], email["SmtpPassword"] ?? "")
            };
            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException)
        {
            _logger.LogError(ex, "Email delivery failed.");
            return false;
        }
    }
}
