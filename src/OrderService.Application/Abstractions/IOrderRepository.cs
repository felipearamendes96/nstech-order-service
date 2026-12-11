using OrderService.Domain.Orders;

namespace OrderService.Application.Abstractions;

public interface IOrderRepository
{
    void Add(Order order);

    /// <summary>
    /// Lê o pedido com os itens e o bloqueia até o fim da transação. Deve vir antes do bloqueio dos produtos.
    /// </summary>
    Task<Order?> LockAsync(Guid id, CancellationToken ct);
}
