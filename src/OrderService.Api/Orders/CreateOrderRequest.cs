using OrderService.Domain.Orders;

namespace OrderService.Api.Orders;

/// <summary>Campos anuláveis para distinguir ausência de valor. Não há preço: ele vem do catálogo.</summary>
internal sealed record CreateOrderRequest(
    Guid? CustomerId, string? Currency, IReadOnlyList<CreateOrderItemRequest?>? Items)
{
    /// <summary>Só pode ser chamado depois da validação.</summary>
    public OrderLine[] ToLines() =>
        Items!.Select(item => new OrderLine(item!.ProductId!.Value, item.Quantity!.Value)).ToArray();
}

internal sealed record CreateOrderItemRequest(Guid? ProductId, int? Quantity);
