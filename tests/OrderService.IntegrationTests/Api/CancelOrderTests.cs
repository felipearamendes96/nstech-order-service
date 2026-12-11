using System.Net;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

public class CancelOrderTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Cancelar_pedido_confirmado_devolve_o_estoque()
    {
        var order = await CreateOrderAsync((A, 3), (B, 2));
        await ConfirmAsync(order.Id);
        Assert.Equal(7, await StockAsync(A));

        var canceled = await (await CancelAsync(order.Id)).ReadOrderAsync();

        Assert.Equivalent(order with { Status = "Canceled" }, canceled, strict: true);
        Assert.Equal("Canceled", await StatusAsync(order.Id));
        Assert.Equal(10, await StockAsync(A));
        Assert.Equal(5, await StockAsync(B));
    }

    [Fact]
    public async Task Cancelar_pedido_nao_confirmado_nao_altera_o_estoque()
    {
        var order = await CreateOrderAsync((A, 3));

        var canceled = await (await CancelAsync(order.Id)).ReadOrderAsync();

        Assert.Equal("Canceled", canceled.Status);
        Assert.Equal("Canceled", await StatusAsync(order.Id));
        Assert.Equal(10, await StockAsync(A));
    }

    [Fact]
    public async Task Cancelar_de_novo_nao_devolve_outra_vez()
    {
        var order = await CreateOrderAsync((A, 3));
        await ConfirmAsync(order.Id);
        var first = await CancelAsync(order.Id);

        var second = await CancelAsync(order.Id);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(10, await StockAsync(A));
    }

    [Fact]
    public async Task Pedido_inexistente_devolve_404()
    {
        var response = await CancelAsync(Guid.NewGuid());

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "order_not_found");
    }

    [Fact]
    public async Task Identificador_malformado_devolve_400()
    {
        var response = await Client.PostAsync("/orders/123/cancel", null);

        await response.AssertInvalidAsync("id");
    }
}
