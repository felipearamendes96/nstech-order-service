using System.Net;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

public class ConfirmOrderTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Confirmar_baixa_o_estoque_de_todos_os_itens()
    {
        var order = await CreateOrderAsync((A, 3), (B, 2));

        var confirmed = await (await ConfirmAsync(order.Id)).ReadOrderAsync();

        Assert.Equivalent(order with { Status = "Confirmed" }, confirmed, strict: true);
        Assert.Equal("Confirmed", await StatusAsync(order.Id));
        Assert.Equal(7, await StockAsync(A));
        Assert.Equal(3, await StockAsync(B));
    }

    [Fact]
    public async Task Confirmar_de_novo_mantem_o_resultado_mesmo_com_estoque_zerado()
    {
        var order = await CreateOrderAsync((C, 1));
        var first = await ConfirmAsync(order.Id);

        var second = await ConfirmAsync(order.Id);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(0, await StockAsync(C));
    }

    [Fact]
    public async Task Confirmar_pedido_cancelado_e_transicao_proibida()
    {
        var order = await CreateOrderAsync((A, 3));
        await CancelAsync(order.Id);

        var response = await ConfirmAsync(order.Id);

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "invalid_transition");
        Assert.Equal(
            "Não é possível confirmar um pedido na situação Canceled.", problem.GetProperty("detail").GetString());
        Assert.Equal("Canceled", await StatusAsync(order.Id));
        Assert.Equal(10, await StockAsync(A));
    }

    [Fact]
    public async Task Falta_de_um_item_nao_baixa_nenhum_e_mantem_o_pedido_Placed()
    {
        var first = await CreateOrderAsync((C, 1));
        var second = await CreateOrderAsync((A, 2), (C, 1));
        await ConfirmAsync(first.Id);

        var response = await ConfirmAsync(second.Id);

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "insufficient_stock");
        Assert.Equal(C, Assert.Single(problem.GetProperty("productIds").EnumerateArray()).GetGuid());
        Assert.Equal("Placed", await StatusAsync(second.Id));
        Assert.Equal(10, await StockAsync(A));
        Assert.Equal(0, await StockAsync(C));
    }

    [Fact]
    public async Task Pedido_inexistente_devolve_404()
    {
        var response = await ConfirmAsync(Guid.NewGuid());

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "order_not_found");
    }

    [Fact]
    public async Task Identificador_malformado_devolve_400()
    {
        var response = await Client.PostAsync("/orders/123/confirm", null);

        await response.AssertInvalidAsync("id");
    }
}
