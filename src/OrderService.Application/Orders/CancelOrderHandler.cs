using OrderService.Application.Abstractions;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Application.Orders;

public sealed class CancelOrderHandler(IOrderRepository orders, IProductRepository products, IUnitOfWork unitOfWork)
{
    public Task<OrderDetails> HandleAsync(Guid id, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync(
            async ct =>
            {
                var order = await orders.LockAsync(id, ct) ?? throw new OrderNotFoundException();

                // Só evita bloquear produtos que não vão mudar; quem decide a transição é o domínio.
                IReadOnlyList<Product> stock = order.Status == OrderStatus.Confirmed
                    ? await products.LockAsync(order.ProductIds, ct)
                    : [];

                order.Cancel(stock);
                return OrderDetails.From(order);
            },
            cancellationToken);
}
