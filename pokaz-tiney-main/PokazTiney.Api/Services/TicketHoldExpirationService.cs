using Microsoft.EntityFrameworkCore;
using PokazTiney.Api.Controllers;
using PokazTiney.Api.Data;

namespace PokazTiney.Api.Services;

public sealed class TicketHoldExpirationService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(15);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TicketHoldExpirationService> _logger;

    public TicketHoldExpirationService(IServiceScopeFactory scopeFactory, ILogger<TicketHoldExpirationService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await TicketHolds.ExpireAsync(db, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to expire overdue ticket holds.");
            }
        }
    }
}
