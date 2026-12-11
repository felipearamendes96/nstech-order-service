using Npgsql;

namespace OrderService.IntegrationTests.Support;

/// <summary>
/// Segura uma linha por uma conexão à parte até todas as chamadas do teste estarem esperando. Disparar
/// chamadas juntas não garante que elas se cruzem; isto garante.
/// </summary>
internal sealed class LockGate : IAsyncDisposable
{
    private readonly PostgresFixture _postgres;
    private readonly NpgsqlConnection _connection;

    private LockGate(PostgresFixture postgres, NpgsqlConnection connection)
    {
        _postgres = postgres;
        _connection = connection;
    }

    public static Task<LockGate> OnOrderAsync(PostgresFixture postgres, Guid id) =>
        OpenAsync(postgres, "SELECT 1 FROM orders WHERE id = $1 FOR UPDATE", id);

    public static Task<LockGate> OnProductAsync(PostgresFixture postgres, Guid id) =>
        OpenAsync(postgres, "SELECT 1 FROM products WHERE id = $1 FOR UPDATE", id);

    /// <summary>Lança exceção se outra transação já estiver com o produto.</summary>
    public static Task<LockGate> OnFreeProductAsync(PostgresFixture postgres, Guid id) =>
        OpenAsync(postgres, "SELECT 1 FROM products WHERE id = $1 FOR UPDATE NOWAIT", id);

    /// <summary>Espera até haver exatamente este número de conexões paradas em um bloqueio.</summary>
    public async Task WaitForBlockedAsync(int count)
    {
        // Fora da transação que segura a linha: dentro dela, pg_stat_activity é lido uma vez só.
        await using var observer = new NpgsqlConnection(_postgres.ConnectionString);
        await observer.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'",
            observer);

        await Eventually.TrueAsync(
            async () => (long)(await command.ExecuteScalarAsync())! == count, $"{count} conexões esperando bloqueio");
    }

    /// <summary>Fechar a conexão desfaz a transação e libera a linha.</summary>
    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private static async Task<LockGate> OpenAsync(PostgresFixture postgres, string sql, Guid id)
    {
        var connection = new NpgsqlConnection(postgres.ConnectionString);
        try
        {
            await connection.OpenAsync();
            await connection.BeginTransactionAsync();
            await using var command = new NpgsqlCommand(sql, connection) { Parameters = { new() { Value = id } } };
            Assert.Equal(1, await command.ExecuteScalarAsync());
            return new LockGate(postgres, connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
