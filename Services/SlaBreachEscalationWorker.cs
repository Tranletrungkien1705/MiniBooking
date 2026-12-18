using MiniBooking.Services;

namespace MiniBooking.Services;

/// <summary>
/// Background worker periodically scanning overdue unconfirmed / waiting appointments
/// and triggering SLA escalation policies.
/// </summary>
public sealed class SlaBreachEscalationWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<SlaBreachEscalationWorker> logger) : BackgroundService
{
    public async Task<object> ScanOnceAsync(CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IRoundRobinAndRoutingService>();
        return await svc.ScanAndEscalateSlaBreachesAsync(ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ScanOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "SlaBreachEscalationWorker scan cycle failed.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
