using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using OrderService.Application.Abstractions;
using OrderService.Application.Orders;
using OrderService.Domain;

namespace OrderService.Api.Orders;

internal static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder routes)
    {
        // A proteção é do grupo: uma rota nova aqui já nasce exigindo token.
        var orders = routes.MapGroup("/orders").RequireAuthorization();

        orders.MapPost("", CreateAsync);
        orders.MapGet("", ListAsync);
        orders.MapGet("{id}", GetAsync);
        orders.MapPost("{id}/confirm", ConfirmAsync);
        orders.MapPost("{id}/cancel", CancelAsync);
    }

    private static async Task<Created<OrderDetails>> CreateAsync(
        CreateOrderRequest request,
        IValidator<CreateOrderRequest> validator,
        CreateOrderHandler handler,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);

        var order = await handler.HandleAsync(
            request.CustomerId!.Value, Currency.FromCode(request.Currency!), request.ToLines(), ct);

        return TypedResults.Created($"/orders/{order.Id}", order);
    }

    private static async Task<Ok<PagedResult<OrderSummary>>> ListAsync(
        [AsParameters] ListOrdersRequest request,
        IValidator<ListOrdersRequest> validator,
        IOrderQueries queries,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);

        return TypedResults.Ok(await queries.ListAsync(request.ToFilter(), ct));
    }

    private static async Task<Ok<OrderDetails>> GetAsync(string id, IOrderQueries queries, CancellationToken ct) =>
        TypedResults.Ok(await queries.GetAsync(ParseId(id), ct) ?? throw new OrderNotFoundException());

    private static async Task<Ok<OrderDetails>> ConfirmAsync(
        string id, ConfirmOrderHandler handler, CancellationToken ct) =>
        TypedResults.Ok(await handler.HandleAsync(ParseId(id), ct));

    private static async Task<Ok<OrderDetails>> CancelAsync(
        string id, CancelOrderHandler handler, CancellationToken ct) =>
        TypedResults.Ok(await handler.HandleAsync(ParseId(id), ct));

    private static Guid ParseId(string id) =>
        RequestValues.ParseId(id)
            ?? throw new ValidationException([new ValidationFailure("id", "O identificador deve ser um UUID.")]);
}
