using OrderService.Domain.Orders;

namespace OrderService.Application.Orders;

/// <summary>Filtro nulo não restringe. Os extremos de data são incluídos e estão em UTC.</summary>
public sealed record OrderFilter(
    Guid? CustomerId, OrderStatus? Status, DateTime? From, DateTime? To, int Page, int PageSize);
