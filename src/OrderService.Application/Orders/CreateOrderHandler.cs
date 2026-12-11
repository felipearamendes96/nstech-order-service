using OrderService.Application.Abstractions;
using OrderService.Domain;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders;

public sealed class CreateOrderHandler(
    IOrderRepository orders, IProductRepository products, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public Task<OrderDetails> HandleAsync(
        Guid customerId, Currency currency, IReadOnlyCollection<OrderLine> lines, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync(
            async ct =>
            {
                var productIds = lines.Select(line => line.ProductId).Distinct().ToArray();
                var catalog = await products.FindAsync(productIds, ct);

                var now = clock.GetUtcNow();
                var order = Order.Place(
                    Guid.CreateVersion7(now), customerId, currency, lines, catalog, now.UtcDateTime);

                orders.Add(order);
                return OrderDetails.From(order);
            },
            cancellationToken);
}
