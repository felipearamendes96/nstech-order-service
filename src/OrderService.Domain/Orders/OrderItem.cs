namespace OrderService.Domain.Orders;

public sealed class OrderItem
{
    // Usado pelo EF Core.
    private OrderItem()
    {
    }

    internal OrderItem(Guid productId, decimal unitPrice, int quantity)
    {
        ProductId = productId;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    public Guid ProductId { get; private set; }

    /// <summary>Preço do produto no momento da criação do pedido; não acompanha o catálogo.</summary>
    public decimal UnitPrice { get; private set; }

    public int Quantity { get; private set; }
}
