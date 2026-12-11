using System.Net;
using Microsoft.EntityFrameworkCore;
using OrderService.Application.Orders;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

/// <summary>
/// Cada proteção tem um teste que falha sem ela. A tabela está em docs/decisions.md.
/// </summary>
public class ConcurrencyTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    // Identificadores só destes testes: o menor é gravado por último, para a ordem física ser a inversa.
    private static readonly Guid LowId = new("0b000000-0000-4000-8000-000000000001");
    private static readonly Guid HighId = new("0b000000-0000-4000-8000-000000000002");

    [Fact]
    public async Task Vinte_confirmacoes_simultaneas_baixam_uma_vez()
    {
        var order = await CreateOrderAsync((A, 3));

        var responses = await RaceAsync(
            await LockGate.OnOrderAsync(Postgres, order.Id),
            () => Enumerable.Range(0, 20).Select(_ => ConfirmAsync(order.Id)));

        foreach (var response in responses)
            Assert.Equal("Confirmed", (await response.ReadOrderAsync()).Status);
        Assert.Equal(7, await StockAsync(A));
    }

    [Fact]
    public async Task Dez_pedidos_disputando_cinco_unidades_confirmam_exatamente_cinco()
    {
        var orders = new List<OrderDetails>();
        for (var i = 0; i < 10; i++)
            orders.Add(await CreateOrderAsync((B, 1)));

        var responses = await RaceAsync(
            await LockGate.OnProductAsync(Postgres, B),
            () => orders.Select(order => ConfirmAsync(order.Id)));

        var refused = responses.Where(response => response.StatusCode != HttpStatusCode.OK).ToArray();
        Assert.Equal(5, refused.Length);
        foreach (var response in refused)
            await response.AssertProblemAsync(HttpStatusCode.Conflict, "insufficient_stock");
        var statuses = await Task.WhenAll(orders.Select(order => StatusAsync(order.Id)));
        Assert.Equal(5, statuses.Count(status => status == "Confirmed"));
        Assert.Equal(5, statuses.Count(status => status == "Placed"));
        Assert.Equal(0, await StockAsync(B));
    }

    [Fact]
    public async Task Vinte_cancelamentos_simultaneos_devolvem_uma_vez()
    {
        var order = await CreateOrderAsync((A, 3));
        await (await ConfirmAsync(order.Id)).ReadOrderAsync();

        var responses = await RaceAsync(
            await LockGate.OnOrderAsync(Postgres, order.Id),
            () => Enumerable.Range(0, 20).Select(_ => CancelAsync(order.Id)));

        foreach (var response in responses)
            Assert.Equal("Canceled", (await response.ReadOrderAsync()).Status);
        Assert.Equal(10, await StockAsync(A));
    }

    [Fact]
    public async Task Confirmar_e_cancelar_juntos_terminam_cancelados_com_estoque_inicial()
    {
        for (var i = 0; i < 20; i++)
        {
            var order = await CreateOrderAsync((A, 3));
            // Alterna quem é disparado primeiro, para exercitar as duas ordens de chegada.
            var confirmFirst = i % 2 == 0;

            var responses = await RaceAsync(
                await LockGate.OnOrderAsync(Postgres, order.Id),
                () => confirmFirst
                    ? [ConfirmAsync(order.Id), CancelAsync(order.Id)]
                    : [CancelAsync(order.Id), ConfirmAsync(order.Id)]);

            var (confirmation, cancellation) =
                confirmFirst ? (responses[0], responses[1]) : (responses[1], responses[0]);
            if (confirmation.StatusCode != HttpStatusCode.OK)
                await confirmation.AssertProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
            Assert.Equal("Canceled", (await cancellation.ReadOrderAsync()).Status);
            Assert.Equal("Canceled", await StatusAsync(order.Id));
            Assert.Equal(10, await StockAsync(A));
        }
    }

    [Fact]
    public async Task Pedidos_com_os_mesmos_produtos_em_ordem_inversa_confirmam_sem_travar()
    {
        for (var i = 0; i < 30; i++)
        {
            await Postgres.ResetAsync();
            var first = await CreateOrderAsync((A, 1), (B, 1));
            var second = await CreateOrderAsync((B, 1), (A, 1));

            var responses = await Task.WhenAll(ConfirmAsync(first.Id), ConfirmAsync(second.Id));

            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            Assert.Equal(8, await StockAsync(A));
            Assert.Equal(3, await StockAsync(B));
        }
    }

    [Fact]
    public async Task Confirmar_bloqueia_os_produtos_em_ordem_de_id()
    {
        var order = await CreateOrderWithInvertedProductsAsync();

        await AssertLocksInIdOrderAsync(() => ConfirmAsync(order.Id));

        Assert.Equal(9, await StockAsync(LowId));
        Assert.Equal(9, await StockAsync(HighId));
    }

    [Fact]
    public async Task Cancelar_bloqueia_os_produtos_em_ordem_de_id()
    {
        var order = await CreateOrderWithInvertedProductsAsync();
        // Direto no banco: confirmar pela API regravaria os produtos e desfaria a ordem física invertida.
        await using (var db = Postgres.CreateDbContext())
            await db.Database.ExecuteSqlAsync($"UPDATE orders SET status = 'Confirmed' WHERE id = {order.Id}");

        await AssertLocksInIdOrderAsync(() => CancelAsync(order.Id));

        Assert.Equal(11, await StockAsync(LowId));
        Assert.Equal(11, await StockAsync(HighId));
    }

    [Fact]
    public async Task Criar_pedido_nao_espera_confirmacao_do_mesmo_produto()
    {
        var order = await CreateOrderAsync((A, 1), (B, 1));
        Task<HttpResponseMessage> confirmation;

        await using (var gate = await LockGate.OnProductAsync(Postgres, B))
        {
            // A confirmação fica com A bloqueado, esperando B.
            confirmation = ConfirmAsync(order.Id);
            await gate.WaitForBlockedAsync(1);

            await CreateOrderAsync((A, 1)).WaitAsync(Limit);

            Assert.False(confirmation.IsCompleted);
        }

        Assert.Equal("Confirmed", (await (await confirmation).ReadOrderAsync()).Status);
    }

    /// <summary>Solta as chamadas só depois que todas estiverem esperando a linha disputada.</summary>
    private static async Task<HttpResponseMessage[]> RaceAsync(
        LockGate gate, Func<IEnumerable<Task<HttpResponseMessage>>> startCalls)
    {
        Task<HttpResponseMessage>[] running;
        await using (gate)
        {
            running = startCalls().ToArray();
            await gate.WaitForBlockedAsync(running.Length);
        }

        return await Task.WhenAll(running);
    }

    /// <summary>
    /// Parada no produto de menor id, a chamada ainda não pode ter bloqueado o de maior id.
    /// </summary>
    private async Task AssertLocksInIdOrderAsync(Func<Task<HttpResponseMessage>> call)
    {
        Task<HttpResponseMessage> running;
        await using (var gate = await LockGate.OnProductAsync(Postgres, LowId))
        {
            running = call();
            await gate.WaitForBlockedAsync(1);

            await using var free = await LockGate.OnFreeProductAsync(Postgres, HighId);
        }

        await (await running).ReadOrderAsync();
    }

    private async Task<OrderDetails> CreateOrderWithInvertedProductsAsync()
    {
        await using var db = Postgres.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO products (id, unit_price, currency, available_quantity)
             VALUES ({HighId}, 1, 'BRL', 10), ({LowId}, 1, 'BRL', 10)
             """);
        return await CreateOrderAsync((LowId, 1), (HighId, 1));
    }
}
