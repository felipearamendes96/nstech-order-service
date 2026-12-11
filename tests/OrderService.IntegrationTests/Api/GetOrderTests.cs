using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

public class GetOrderTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Consulta_traz_todos_os_campos_e_itens()
    {
        var customerId = Guid.NewGuid();
        var created = await (await Client.PostOrderAsync(customerId, "BRL", (A, 3), (B, 2)))
            .ReadOrderAsync(HttpStatusCode.Created);

        // Lido como JSON, e não como objeto, para conferir os nomes publicados no contrato.
        var order = await Client.GetFromJsonAsync<JsonElement>($"/orders/{created.Id}");

        Assert.Equal(
            ["id", "customerId", "status", "currency", "total", "createdAt", "items"],
            order.EnumerateObject().Select(field => field.Name));
        Assert.Equal(created.Id, order.GetProperty("id").GetGuid());
        Assert.Equal(customerId, order.GetProperty("customerId").GetGuid());
        Assert.Equal("Placed", order.GetProperty("status").GetString());
        Assert.Equal("BRL", order.GetProperty("currency").GetString());
        Assert.Equal("81.00", order.GetProperty("total").GetRawText());
        Assert.Equal(created.CreatedAt, order.GetProperty("createdAt").GetDateTime());
        Assert.EndsWith("Z", order.GetProperty("createdAt").GetString());
        Assert.Equal(
            $$"""[{"productId":"{{A}}","unitPrice":10.00,"quantity":3},{"productId":"{{B}}","unitPrice":25.50,"quantity":2}]""",
            order.GetProperty("items").GetRawText());
    }

    [Fact]
    public async Task Mudanca_de_preco_no_catalogo_nao_altera_pedido_existente()
    {
        var created = await CreateOrderAsync((A, 3));
        await using (var db = Postgres.CreateDbContext())
            await db.Database.ExecuteSqlAsync($"UPDATE products SET unit_price = 99 WHERE id = {A}");

        var order = await (await Client.GetAsync($"/orders/{created.Id}")).ReadOrderAsync();

        Assert.Equal(30.00m, order.Total);
        Assert.Equal(10.00m, Assert.Single(order.Items).UnitPrice);
    }

    [Fact]
    public async Task Pedido_inexistente_devolve_404()
    {
        var response = await Client.GetAsync($"/orders/{Guid.NewGuid()}");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "order_not_found");
    }

    [Fact]
    public async Task Identificador_malformado_devolve_400()
    {
        var response = await Client.GetAsync("/orders/123");

        await response.AssertInvalidAsync("id");
    }
}
