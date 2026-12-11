using OrderService.Domain.Orders;

namespace OrderService.Application.Orders;

/// <summary>Pedido na listagem, sem os itens.</summary>
public sealed record OrderSummary(
    Guid Id, Guid CustomerId, string Status, string Currency, decimal Total, DateTime CreatedAt)
{
    public static OrderSummary From(Order order) => new(
        order.Id, order.CustomerId, order.Status.ToString(), order.Currency.Code, order.Total, order.CreatedAt);
}
