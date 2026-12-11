using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OrderService.Application.Orders;

namespace OrderService.IntegrationTests.Support;

/// <summary>Os testes desta coleção dividem um banco e uma API, e por isso rodam um por vez.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

public sealed class ApiFixture : IAsyncLifetime
{
    public PostgresFixture Postgres { get; } = new();

    public ApiFactory Api { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Postgres.InitializeAsync();
        Api = new ApiFactory(Postgres.ConnectionString);
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await Postgres.DisposeAsync();
    }
}

/// <summary>Começa cada teste com o banco só com os produtos de exemplo.</summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTest(ApiFixture fixture) : IAsyncLifetime
{
    protected PostgresFixture Postgres => fixture.Postgres;

    protected ApiFactory Api => fixture.Api;

    /// <summary>Cliente já com token.</summary>
    protected HttpClient Client { get; } = fixture.Api.CreateAuthenticatedClient();

    public Task InitializeAsync() => Postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected Task<HttpResponseMessage> PostOrderAsync(params (Guid ProductId, int Quantity)[] items) =>
        PostOrderAsync("BRL", items);

    protected Task<HttpResponseMessage> PostOrderAsync(
        string currency, params (Guid ProductId, int Quantity)[] items) =>
        Client.PostOrderAsync(Guid.NewGuid(), currency, items);

    protected Task<OrderDetails> CreateOrderAsync(params (Guid ProductId, int Quantity)[] items) =>
        Client.CreateOrderAsync(items);

    protected Task<HttpResponseMessage> ConfirmAsync(Guid orderId) => Client.ConfirmAsync(orderId);

    protected Task<HttpResponseMessage> CancelAsync(Guid orderId) => Client.CancelAsync(orderId);

    protected async Task<string> StatusAsync(Guid orderId) =>
        (await (await Client.GetAsync($"/orders/{orderId}")).ReadOrderAsync()).Status;

    protected async Task<int> StockAsync(Guid productId)
    {
        await using var db = Postgres.CreateDbContext();
        return await db.Products
            .Where(product => product.Id == productId)
            .Select(product => product.AvailableQuantity)
            .SingleAsync();
    }

    protected async Task<int> OrderCountAsync()
    {
        await using var db = Postgres.CreateDbContext();
        return await db.Orders.CountAsync();
    }
}

internal static class OrderCalls
{
    public static Task<HttpResponseMessage> PostOrderAsync(
        this HttpClient client, Guid customerId, string currency, params (Guid ProductId, int Quantity)[] items) =>
        client.PostAsJsonAsync("/orders", new
        {
            customerId,
            currency,
            items = items.Select(item => new { productId = item.ProductId, quantity = item.Quantity }),
        });

    public static async Task<OrderDetails> CreateOrderAsync(
        this HttpClient client, params (Guid ProductId, int Quantity)[] items)
    {
        var response = await client.PostOrderAsync(Guid.NewGuid(), "BRL", items);
        return await response.ReadOrderAsync(HttpStatusCode.Created);
    }

    public static Task<HttpResponseMessage> ConfirmAsync(this HttpClient client, Guid orderId) =>
        client.PostAsync($"/orders/{orderId}/confirm", null);

    public static Task<HttpResponseMessage> CancelAsync(this HttpClient client, Guid orderId) =>
        client.PostAsync($"/orders/{orderId}/cancel", null);

    public static async Task<OrderDetails> ReadOrderAsync(
        this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderDetails>())!;
    }
}
