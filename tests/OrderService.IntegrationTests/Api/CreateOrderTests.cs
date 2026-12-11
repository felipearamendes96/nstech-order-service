using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

public class CreateOrderTests(ApiFixture fixture) : ApiTest(fixture)
{
    private const string Customer = "\"customerId\":\"5b0c6f0e-3c53-4a53-9d0f-0a3b7b1f9a10\"";
    private const string Product = "\"productId\":\"0a000000-0000-4000-8000-000000000001\"";

    [Fact]
    public async Task Cria_pedido_com_total_do_catalogo_sem_alterar_estoque()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var customerId = Guid.NewGuid();

        var response = await Client.PostOrderAsync(customerId, "brl", (A, 3), (B, 2));

        var order = await response.ReadOrderAsync(HttpStatusCode.Created);
        Assert.Equal(customerId, order.CustomerId);
        Assert.Equal("Placed", order.Status);
        Assert.Equal("BRL", order.Currency);
        Assert.Equal(81.00m, order.Total);
        Assert.InRange(order.CreatedAt, before, DateTime.UtcNow.AddSeconds(1));
        Assert.Collection(
            order.Items,
            item => Assert.Equal((A, 10.00m, 3), (item.ProductId, item.UnitPrice, item.Quantity)),
            item => Assert.Equal((B, 25.50m, 2), (item.ProductId, item.UnitPrice, item.Quantity)));
        Assert.Equal(10, await StockAsync(A));
        Assert.Equal(5, await StockAsync(B));
    }

    [Fact]
    public async Task Criacao_devolve_201_com_endereco_que_abre_o_pedido()
    {
        var created = await PostOrderAsync((B, 2), (A, 3));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var opened = await Client.GetAsync(created.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.Equal(await created.Content.ReadAsStringAsync(), await opened.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL", "items":[] }""", "items")]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL" }""", "items")]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL", "items":[null] }""", "items[0]")]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL", "items":[{ {{Product}}, "quantity":0 }] }""", "items[0].quantity")]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL", "items":[{ {{Product}}, "quantity":1 }, { {{Product}}, "quantity":-1 }] }""", "items[1].quantity")]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL", "items":[{ {{Product}} }] }""", "items[0].quantity")]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL", "items":[{ "quantity":1 }] }""", "items[0].productId")]
    [InlineData($$"""{ {{Customer}}, "currency":"BRL", "items":[{ {{Product}}, "quantity":2147483647 }, { {{Product}}, "quantity":1 }] }""", "items")]
    [InlineData($$"""{ "currency":"BRL", "items":[{ {{Product}}, "quantity":1 }] }""", "customerId")]
    [InlineData($$"""{ "customerId":"00000000-0000-0000-0000-000000000000", "currency":"BRL", "items":[{ {{Product}}, "quantity":1 }] }""", "customerId")]
    [InlineData($$"""{ {{Customer}}, "items":[{ {{Product}}, "quantity":1 }] }""", "currency")]
    [InlineData($$"""{ {{Customer}}, "currency":"REAL", "items":[{ {{Product}}, "quantity":1 }] }""", "currency")]
    [InlineData("{}", "customerId", "currency", "items")]
    public async Task Entrada_invalida_indica_o_campo_e_nao_grava_pedido(string body, params string[] fields)
    {
        var response = await Client.PostAsync("/orders", new StringContent(body, Encoding.UTF8, "application/json"));

        await response.AssertInvalidAsync(fields);
        Assert.Equal(0, await OrderCountAsync());
    }

    [Fact]
    public async Task Pedido_no_limite_de_itens_e_aceito()
    {
        var products = await AddProductsAsync(1_000);

        var response = await PostOrderAsync([.. products.Select(id => (id, 1))]);

        var order = await response.ReadOrderAsync(HttpStatusCode.Created);
        Assert.Equal(1_000, order.Items.Count);
        Assert.Equal(1, await OrderCountAsync());
    }

    [Fact]
    public async Task Limite_de_itens_conta_as_linhas_enviadas_antes_da_soma()
    {
        // Com estoque de sobra, só o limite pode recusar: somadas, as linhas viram um item.
        await using (var db = Postgres.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE products SET available_quantity = 5000 WHERE id = {A}");
        }

        var accepted = await PostOrderAsync([.. Enumerable.Repeat((A, 1), 1_000)]);
        var refused = await PostOrderAsync([.. Enumerable.Repeat((A, 1), 1_001)]);

        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        await refused.AssertInvalidAsync("items");
        Assert.Equal(1, await OrderCountAsync());
    }

    [Fact]
    public async Task Lista_muito_grande_de_itens_invalidos_recebe_resposta_curta()
    {
        var items = string.Join(',', Enumerable.Repeat("{}", 200_000));
        var body = $$"""{ {{Customer}}, "currency":"BRL", "items":[{{items}}] }""";

        var response = await Client.PostAsync("/orders", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.InRange((await response.Content.ReadAsByteArrayAsync()).Length, 1, 1_024);
        await response.AssertInvalidAsync("items");
        Assert.Equal(0, await OrderCountAsync());
    }

    [Fact]
    public async Task Produto_inexistente_recusa_o_pedido_inteiro()
    {
        var unknown = Guid.NewGuid();

        var response = await PostOrderAsync((A, 1), (unknown, 1));

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "product_not_found");
        Assert.Equal([unknown], ProductIds(problem));
        Assert.Equal(0, await OrderCountAsync());
    }

    [Fact]
    public async Task Aceita_exatamente_o_disponivel_e_recusa_uma_unidade_a_mais()
    {
        var accepted = await PostOrderAsync((B, 5));
        var refused = await PostOrderAsync((B, 6));

        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        var problem = await refused.AssertProblemAsync(HttpStatusCode.Conflict, "insufficient_stock");
        Assert.Equal([B], ProductIds(problem));
        Assert.Equal($"Estoque insuficiente para: {B}.", problem.GetProperty("detail").GetString());
        Assert.Equal(1, await OrderCountAsync());
    }

    [Fact]
    public async Task Linhas_repetidas_viram_um_item_com_a_soma()
    {
        var order = await CreateOrderAsync((A, 2), (A, 3));

        var item = Assert.Single(order.Items);
        Assert.Equal((A, 5), (item.ProductId, item.Quantity));
        Assert.Equal(50.00m, order.Total);
    }

    [Fact]
    public async Task Preco_enviado_no_item_e_ignorado()
    {
        var response = await Client.PostAsJsonAsync("/orders", new
        {
            customerId = Guid.NewGuid(),
            currency = "BRL",
            items = new[] { new { productId = A, quantity = 1, unitPrice = 0.01m } },
        });

        var order = await response.ReadOrderAsync(HttpStatusCode.Created);
        Assert.Equal(10.00m, order.Total);
        Assert.Equal(10.00m, Assert.Single(order.Items).UnitPrice);
    }

    [Fact]
    public async Task Moeda_diferente_da_do_produto_e_recusada()
    {
        var response = await PostOrderAsync("USD", (A, 1), (E, 1));

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "currency_mismatch");
        Assert.Equal([A], ProductIds(problem));
        Assert.Equal(
            $"O pedido está em USD, mas há produto com preço em BRL: {A}.", problem.GetProperty("detail").GetString());
        Assert.Equal(0, await OrderCountAsync());
    }

    private async Task<Guid[]> AddProductsAsync(int count)
    {
        var ids = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        await using var db = Postgres.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO products (id, unit_price, currency, available_quantity)
            SELECT id, 1.00, 'BRL', 1 FROM unnest({ids}) AS id
            """);
        return ids;
    }

    private static IEnumerable<Guid> ProductIds(JsonElement problem) =>
        problem.GetProperty("productIds").EnumerateArray().Select(id => id.GetGuid());
}
