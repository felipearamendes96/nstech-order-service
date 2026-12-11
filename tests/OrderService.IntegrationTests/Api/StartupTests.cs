using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using OrderService.Infrastructure.Persistence;
using OrderService.IntegrationTests.Support;
using Testcontainers.PostgreSql;

namespace OrderService.IntegrationTests.Api;

public class StartupTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Subida_em_banco_vazio_cria_esquema_e_produtos()
    {
        await using var api = new ApiFactory(NewDatabase());
        api.CreateClient();

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(5, await db.Products.CountAsync());
        Assert.Contains("Banco pronto", api.Logs.Text);
    }

    [Fact]
    public async Task Reiniciar_preserva_pedidos_e_estoque_e_nao_duplica_produtos()
    {
        var database = NewDatabase();
        Guid orderId;
        await using (var firstRun = new ApiFactory(database))
        {
            var client = firstRun.CreateAuthenticatedClient();
            orderId = (await client.CreateOrderAsync((SampleProducts.A, 3))).Id;
            await (await client.ConfirmAsync(orderId)).ReadOrderAsync();
        }

        await using var secondRun = new ApiFactory(database);
        var order = await (await secondRun.CreateAuthenticatedClient().GetAsync($"/orders/{orderId}")).ReadOrderAsync();

        using var scope = secondRun.Services.CreateScope();
        var stock = await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Products
            .ToDictionaryAsync(product => product.Id, product => product.AvailableQuantity);
        Assert.Equal("Confirmed", order.Status);
        Assert.Equal(5, stock.Count);
        Assert.Equal(7, stock[SampleProducts.A]);
    }

    [Fact]
    public async Task Subida_aguarda_o_banco_ficar_disponivel()
    {
        await using var container = new PostgreSqlBuilder(PostgresFixture.Image).Build();
        await container.StartAsync();
        await container.PauseAsync();

        await using var api = new ApiFactory($"{container.GetConnectionString()};Timeout=1");
        var startup = Task.Run(api.CreateClient);
        await Eventually.TrueAsync(
            () => Task.FromResult(api.Logs.Text.Contains("Banco indisponível")), "aviso de banco indisponível");
        Assert.False(startup.IsCompleted);

        await container.UnpauseAsync();
        await startup;

        Assert.Contains("Banco pronto", api.Logs.Text);
    }

    [Fact]
    public async Task Subida_encerra_com_a_causa_quando_o_prazo_acaba()
    {
        const string password = "senha-do-banco";
        await using var api = new ApiFactory(
            $"Host=127.0.0.1;Port={UnusedPort()};Database=orders;Username=orders;Password={password}")
        {
            Settings = { ["Database:StartupTimeoutSeconds"] = "1" },
        };

        var failure = Assert.ThrowsAny<Exception>(api.CreateClient);

        Assert.True(DatabaseErrors.IsUnavailable(failure));
        Assert.Contains("Failed to connect to 127.0.0.1", api.Logs.Text);
        Assert.DoesNotContain(password, api.Logs.Text);
    }

    [Theory]
    [InlineData("Jwt:SigningKey", "")]
    [InlineData("Jwt:SigningKey", "curta-demais")]
    [InlineData("Jwt:SigningKey", "dev-only-signing-key-do-not-use-in-production")]
    [InlineData("Auth:Username", "")]
    [InlineData("Auth:Password", "")]
    [InlineData("Auth:Password", "dev-only-password")]
    public async Task Fora_de_desenvolvimento_nao_sobe_sem_chave_ou_com_valor_de_desenvolvimento(
        string setting, string value)
    {
        await using var api = new ApiFactory(Postgres.ConnectionString)
        {
            Environment = "Production",
            Settings = { [setting] = value },
        };

        var failure = Assert.Throws<OptionsValidationException>(api.CreateClient);

        Assert.Contains(setting, failure.Message);
        if (value != "")
            Assert.DoesNotContain(value, failure.Message);
    }

    private string NewDatabase() =>
        new NpgsqlConnectionStringBuilder(Postgres.ConnectionString) { Database = $"startup_{Guid.NewGuid():N}" }
            .ConnectionString;

    private static int UnusedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
