using OrderService.Domain.Orders;

namespace OrderService.Application.Orders;

public sealed record OrderDetails(
    Guid Id,
    Guid CustomerId,
    string Status,
    string Currency,
    decimal Total,
    DateTime CreatedAt,
    IReadOnlyList<OrderItemDetails> Items)
{
    /// <summary>Os itens saem ordenados por produto, para a resposta ser sempre igual.</summary>
    public static OrderDetails From(Order order) => new(
        order.Id,
        order.CustomerId,
        order.Status.ToString(),
        order.Currency.Code,
        order.Total,
        order.CreatedAt,
        order.Items
            .OrderBy(item => item.ProductId)
            .Select(item => new OrderItemDetails(item.ProductId, item.UnitPrice, item.Quantity))
            .ToArray());
}

public sealed record OrderItemDetails(Guid ProductId, decimal UnitPrice, int Quantity);
