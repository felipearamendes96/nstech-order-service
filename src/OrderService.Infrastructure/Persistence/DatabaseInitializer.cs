using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace OrderService.Infrastructure.Persistence;

/// <summary>
/// Prepara o banco antes de a API abrir a porta. Uma falha aqui encerra o processo, e o .NET
/// registra a causa.
/// </summary>
internal sealed class DatabaseInitializer(
    IServiceScopeFactory scopeFactory,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        await MigrateWhenAvailableAsync(db, cancellationToken);
        await SampleProducts.InsertMissingAsync(db, cancellationToken);

        logger.LogInformation("Banco pronto");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task MigrateWhenAvailableAsync(OrderDbContext db, CancellationToken ct)
    {
        var timeout = TimeSpan.FromSeconds(options.Value.StartupTimeoutSeconds);
        var start = Stopwatch.GetTimestamp();

        while (true)
        {
            try
            {
                await db.Database.MigrateAsync(ct);
                return;
            }
            catch (Exception exception)
                when (DatabaseErrors.IsUnavailable(exception) && Stopwatch.GetElapsedTime(start) < timeout)
            {
                logger.LogWarning("Banco indisponível. Nova tentativa em {Delay} segundo(s)", RetryDelay.TotalSeconds);
                await Task.Delay(RetryDelay, ct);
            }
        }
    }
}
