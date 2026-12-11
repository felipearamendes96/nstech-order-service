using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderService.Application.Orders;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

public class ListOrdersTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly DateTime Noon = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Lista_traz_os_campos_do_contrato()
    {
        var order = await CreateOrderAsync((A, 3), (B, 2));

        var page = await Client.GetFromJsonAsync<JsonElement>("/orders");

        var createdAt = JsonSerializer.Serialize(order.CreatedAt);
        Assert.Equal(
            $$"""{"items":[{"id":"{{order.Id}}","customerId":"{{order.CustomerId}}","status":"Placed","currency":"BRL","total":81.00,"createdAt":{{createdAt}}}],"page":1,"pageSize":20,"totalItems":1,"totalPages":1}""",
            page.GetRawText());
    }

    [Fact]
    public async Task Paginas_nao_repetem_nem_pulam_pedidos()
    {
        // Só três datas para 25 pedidos: sem desempate fixo, as páginas se misturariam.
        for (var i = 0; i < 25; i++)
            await InsertOrderAsync(createdAt: Noon.AddMinutes(i % 3));

        var pages = new List<PagedResult<OrderSummary>>();
        for (var number = 1; number <= 3; number++)
            pages.Add(await ListAsync($"?page={number}&pageSize=10"));

        Assert.Equal([10, 10, 5], pages.Select(page => page.Items.Count));
        Assert.All(pages, page => Assert.Equal((25, 3), (page.TotalItems, page.TotalPages)));
        var orders = pages.SelectMany(page => page.Items).ToArray();
        Assert.Equal(25, orders.Select(order => order.Id).Distinct().Count());
        Assert.Equal(orders.OrderByDescending(order => order.CreatedAt).ThenByDescending(order => order.Id), orders);
    }

    [Fact]
    public async Task Sem_paginacao_informada_devolve_no_maximo_vinte()
    {
        for (var i = 0; i < 21; i++)
            await InsertOrderAsync();

        var page = await ListAsync("");

        Assert.Equal(20, page.Items.Count);
        Assert.Equal((1, 20, 21, 2), (page.Page, page.PageSize, page.TotalItems, page.TotalPages));
    }

    [Fact]
    public async Task Filtros_isolados_e_combinados_trazem_so_o_que_atende_a_todos()
    {
        Guid[] customers = [Guid.NewGuid(), Guid.NewGuid()];
        string[] statuses = ["Placed", "Confirmed", "Canceled"];
        DateTime[] dates = [Noon.AddDays(-1), Noon, Noon.AddDays(1)];
        foreach (var customer in customers)
            foreach (var status in statuses)
                foreach (var date in dates)
                    await InsertOrderAsync(customer, status, date);

        var byCustomer = await ListAsync($"?customerId={customers[0]}");
        var byStatus = await ListAsync("?status=confirmed");
        var byFrom = await ListAsync("?from=2026-12-09");
        var byTo = await ListAsync("?to=2026-12-09");
        var byAll = await ListAsync($"?customerId={customers[1]}&status=Canceled&from=2026-12-09&to=2026-12-09");

        Assert.Equal(9, byCustomer.TotalItems);
        Assert.All(byCustomer.Items, order => Assert.Equal(customers[0], order.CustomerId));
        Assert.Equal(6, byStatus.TotalItems);
        Assert.All(byStatus.Items, order => Assert.Equal("Confirmed", order.Status));
        Assert.Equal(12, byFrom.TotalItems);
        Assert.All(byFrom.Items, order => Assert.True(order.CreatedAt >= dates[1]));
        Assert.Equal(12, byTo.TotalItems);
        Assert.All(byTo.Items, order => Assert.True(order.CreatedAt <= dates[1]));
        var single = Assert.Single(byAll.Items);
        Assert.Equal((customers[1], "Canceled", dates[1]), (single.CustomerId, single.Status, single.CreatedAt));
    }

    [Theory]
    [InlineData("status=Pago", "status")]
    [InlineData("status=1", "status")]
    [InlineData("from=ontem", "from")]
    [InlineData("to=2026-13-01", "to")]
    [InlineData("from=2026-12-09T18:00:00+03:00", "from")]
    [InlineData("from=2026-12-10&to=2026-12-09", "from")]
    [InlineData("customerId=123", "customerId")]
    [InlineData("page=0", "page")]
    [InlineData("page=2147483647", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task Parametro_invalido_e_recusado_com_o_nome_do_campo(string query, string field)
    {
        var response = await Client.GetAsync($"/orders?{query}");

        await response.AssertInvalidAsync(field);
    }

    [Fact]
    public async Task Pedidos_criados_nos_extremos_do_intervalo_aparecem()
    {
        var first = await InsertOrderAsync(createdAt: Noon);
        var last = await InsertOrderAsync(createdAt: Noon.AddHours(1));
        await InsertOrderAsync(createdAt: Noon.AddMicroseconds(-1));
        await InsertOrderAsync(createdAt: Noon.AddHours(1).AddMicroseconds(1));

        var page = await ListAsync("?from=2026-12-09T12:00:00Z&to=2026-12-09T13:00:00Z");

        Assert.Equal([last, first], page.Items.Select(order => order.Id));
    }

    [Fact]
    public async Task Data_devolvida_pela_api_serve_de_inicio_e_fim()
    {
        await CreateOrderAsync((A, 1));
        var created = await (await PostOrderAsync((A, 1))).Content.ReadFromJsonAsync<JsonElement>();
        await CreateOrderAsync((A, 1));
        var createdAt = created.GetProperty("createdAt").GetString();

        var page = await ListAsync($"?from={createdAt}&to={createdAt}");

        Assert.Equal(created.GetProperty("id").GetGuid(), Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task Sem_resultado_ou_alem_da_ultima_pagina_devolve_lista_vazia()
    {
        await InsertOrderAsync();

        var noMatch = await ListAsync($"?customerId={Guid.NewGuid()}");
        var beyondLast = await ListAsync("?page=2");

        Assert.Empty(noMatch.Items);
        Assert.Equal((0, 0), (noMatch.TotalItems, noMatch.TotalPages));
        Assert.Empty(beyondLast.Items);
        Assert.Equal((1, 1), (beyondLast.TotalItems, beyondLast.TotalPages));
    }

    [Fact]
    public async Task Filtro_por_Draft_devolve_lista_vazia()
    {
        await CreateOrderAsync((A, 1));

        Assert.Empty((await ListAsync("?status=Draft")).Items);
    }

    [Fact]
    public async Task Parametros_vazios_valem_como_nao_informados()
    {
        await InsertOrderAsync();

        var page = await ListAsync("?customerId=&status=&from=&to=&page=&pageSize=");

        Assert.Single(page.Items);
        Assert.Equal((1, 20), (page.Page, page.PageSize));
    }

    [Fact]
    public async Task Listagem_faz_duas_consultas_com_qualquer_tamanho_de_pagina()
    {
        for (var i = 0; i < 5; i++)
            await CreateOrderAsync((A, 1), (B, 1));

        foreach (var pageSize in new[] { 1, 5 })
        {
            var before = Api.Queries.Count;
            var page = await ListAsync($"?pageSize={pageSize}");

            Assert.Equal(pageSize, page.Items.Count);
            Assert.Equal(2, Api.Queries.Count - before);
        }
    }

    private async Task<PagedResult<OrderSummary>> ListAsync(string query)
    {
        var response = await Client.GetAsync($"/orders{query}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<OrderSummary>>())!;
    }

    /// <summary>Grava direto no banco, porque a API não deixa escolher a data nem a situação.</summary>
    private async Task<Guid> InsertOrderAsync(
        Guid? customerId = null, string status = "Placed", DateTime? createdAt = null)
    {
        var id = Guid.NewGuid();
        await using var db = Postgres.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO orders (id, customer_id, status, currency, total, created_at)
             VALUES ({id}, {customerId ?? Guid.NewGuid()}, {status}, 'BRL', 10, {createdAt ?? Noon})
             """);
        return id;
    }
}
