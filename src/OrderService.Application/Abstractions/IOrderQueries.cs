using OrderService.Application.Orders;

namespace OrderService.Application.Abstractions;

public interface IOrderQueries
{
    Task<OrderDetails?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Mais recentes primeiro, com desempate fixo.</summary>
    Task<PagedResult<OrderSummary>> ListAsync(OrderFilter filter, CancellationToken ct);
}
