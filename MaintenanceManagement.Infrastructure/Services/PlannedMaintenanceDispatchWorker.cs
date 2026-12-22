using System;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>Oturum açan kullanıcı gerekmeden otomatik iş emri oluşturur.</summary>
public sealed class PlannedMaintenanceDispatchWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<PlannedMaintenanceDispatchWorker> _logger;
    public PlannedMaintenanceDispatchWorker(IServiceScopeFactory scopes,
        ILogger<PlannedMaintenanceDispatchWorker> logger)
    { _scopes = scopes; _logger = logger; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Startup'ta denetle, ardından her 2 dakikada bir tekrar et.
        await RunOnceAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2));
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await RunOnceAsync(stoppingToken);
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IPlannedMaintenanceModuleService>();
            var count = await service.DispatchDueAsync(ct);
            if (count > 0) _logger.LogInformation("{Count} planlı bakım iş emri oluşturuldu.", count);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { _logger.LogError(ex, "Planlı bakım otomasyonu denetlenemedi."); }
    }
}
