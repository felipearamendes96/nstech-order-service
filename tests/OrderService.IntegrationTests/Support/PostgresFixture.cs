using Microsoft.EntityFrameworkCore;
using OrderService.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace OrderService.IntegrationTests.Support;

/// <summary>Um Postgres real, com o esquema criado pelas migrations.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Image = "postgres:17-alpine";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image).Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public OrderDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<OrderDbContext>().UseNpgsql(ConnectionString).Options);

    /// <summary>Apaga tudo e recarrega os produtos de exemplo.</summary>
    public async Task ResetAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlAsync($"TRUNCATE orders, order_items, products");
        await SampleProducts.InsertMissingAsync(db, CancellationToken.None);
    }
}
