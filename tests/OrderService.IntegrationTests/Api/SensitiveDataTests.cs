using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Application.Abstractions;
using OrderService.Application.Orders;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

public class SensitiveDataTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Logs_e_erros_nao_expoem_token_credencial_nem_cliente()
    {
        const string wrongPassword = "senha-digitada-errada";
        const string customerDocument = "123.456.789-00";
        var customerId = Guid.NewGuid();
        // API própria, para o log capturado ir da subida até a última chamada.
        await using var api = new ApiFactory(Postgres.ConnectionString);
        var client = api.CreateAuthenticatedClient();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var forged = api.CreateClient();
        forged.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", $"{token}x");

        var order = await (await client.PostOrderAsync(customerId, "BRL", (A, 3)))
            .ReadOrderAsync(HttpStatusCode.Created);
        HttpResponseMessage[] successes =
        [
            await client.PostAsJsonAsync(
                "/auth/token", new { username = ApiFactory.Username, password = ApiFactory.Password }),
            await client.ConfirmAsync(order.Id),
            await client.ConfirmAsync(order.Id),
            await client.CancelAsync(order.Id),
            await client.GetAsync($"/orders/{order.Id}"),
            await client.GetAsync($"/orders?customerId={customerId}"),
        ];
        HttpResponseMessage[] refusals =
        [
            await client.PostAsJsonAsync(
                "/auth/token", new { username = ApiFactory.Username, password = wrongPassword }),
            await forged.GetAsync($"/orders?customerId={customerId}"),
            await client.PostOrderAsync(customerId, "BRL"),
            await client.PostOrderAsync(customerId, "BRL", (Guid.NewGuid(), 1)),
            await client.PostOrderAsync(customerId, "USD", (A, 1)),
            await client.PostOrderAsync(customerId, "BRL", (D, 1)),
            await client.PostAsJsonAsync("/orders", new { customerId = customerDocument }),
            await client.ConfirmAsync(order.Id),
            await client.ConfirmAsync(Guid.NewGuid()),
            await client.GetAsync($"/orders?customerId={customerId}&status=Pago"),
            await client.GetAsync($"/orders?customerId={customerDocument}"),
        ];

        Assert.All(successes, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.All(refusals, response => Assert.InRange((int)response.StatusCode, 400, 499));
        // Sem isto, o teste passaria mesmo se nenhum log fosse capturado.
        Assert.Contains("Banco pronto", api.Logs.Text);
        var exposed = new List<string> { api.Logs.Text };
        foreach (var refusal in refusals)
            exposed.Add(await refusal.Content.ReadAsStringAsync());
        string[] secrets =
        [
            token, ApiFactory.Password, ApiFactory.SigningKey, wrongPassword, customerId.ToString(), customerDocument,
        ];
        Assert.All(exposed, text =>
            Assert.All(secrets, secret => Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task Falha_inesperada_devolve_mensagem_generica()
    {
        await using var api = Api.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<IOrderQueries, BrokenOrderQueries>()));
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = Client.DefaultRequestHeaders.Authorization;

        var response = await client.GetAsync("/orders");

        var problem = await response.AssertProblemAsync(HttpStatusCode.InternalServerError, "unexpected_error");
        Assert.Equal("Falha inesperada. Tente novamente mais tarde.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain(BrokenOrderQueries.InternalDetail, await response.Content.ReadAsStringAsync());
        // Quem opera o serviço precisa da causa.
        Assert.Contains(BrokenOrderQueries.InternalDetail, Api.Logs.Text);
    }

    private sealed class BrokenOrderQueries : IOrderQueries
    {
        public const string InternalDetail = "detalhe interno";

        public Task<OrderDetails?> GetAsync(Guid id, CancellationToken ct) =>
            throw new InvalidOperationException(InternalDetail);

        public Task<PagedResult<OrderSummary>> ListAsync(OrderFilter filter, CancellationToken ct) =>
            throw new InvalidOperationException(InternalDetail);
    }
}
