using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Infrastructure.Persistence;
using OrderService.IntegrationTests.Support;
using Testcontainers.PostgreSql;

namespace OrderService.IntegrationTests.Api;

/// <summary>Contêiner próprio, porque o teste o pausa. Pausar mantém a porta publicada.</summary>
public class DatabaseOutageTests
{
    private const string DatabasePassword = "senha-do-banco-de-teste";

    [Fact]
    public async Task Banco_fora_do_ar_falha_sem_efeito_e_a_repeticao_baixa_uma_vez()
    {
        await using var container = new PostgreSqlBuilder(PostgresFixture.Image).WithPassword(DatabasePassword).Build();
        await container.StartAsync();
        await using var api = new ApiFactory(
            $"{container.GetConnectionString()};Timeout=3;Command Timeout=2;Cancellation Timeout=1000");
        var client = api.CreateAuthenticatedClient();
        var order = await client.CreateOrderAsync((SampleProducts.A, 3));

        await container.PauseAsync();
        var refused = await client.ConfirmAsync(order.Id);
        await container.UnpauseAsync();

        await refused.AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "service_unavailable");
        Assert.DoesNotContain(DatabasePassword, await refused.Content.ReadAsStringAsync());
        Assert.Contains("Falha ao atender a requisição", api.Logs.Text);
        Assert.DoesNotContain(DatabasePassword, api.Logs.Text);
        Assert.Equal("Placed", (await (await client.GetAsync($"/orders/{order.Id}")).ReadOrderAsync()).Status);
        Assert.Equal(10, await StockOfAAsync(api));

        var repeated = await client.ConfirmAsync(order.Id);

        Assert.Equal("Confirmed", (await repeated.ReadOrderAsync()).Status);
        Assert.Equal(7, await StockOfAAsync(api));
    }

    private static async Task<int> StockOfAAsync(ApiFactory api)
    {
        using var scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Products
            .Where(product => product.Id == SampleProducts.A)
            .Select(product => product.AvailableQuantity)
            .SingleAsync();
    }
}
