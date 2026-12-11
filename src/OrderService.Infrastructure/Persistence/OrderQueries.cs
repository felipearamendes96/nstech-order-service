using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Application.Orders;
using OrderService.Domain.Orders;

namespace OrderService.Infrastructure.Persistence;

internal sealed class OrderQueries(OrderDbContext db) : IOrderQueries
{
    public async Task<OrderDetails?> GetAsync(Guid id, CancellationToken ct)
    {
        var order = await db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.Id == id, ct);

        return order is null ? null : OrderDetails.From(order);
    }

    public async Task<PagedResult<OrderSummary>> ListAsync(OrderFilter filter, CancellationToken ct)
    {
        var matches = Apply(filter, db.Orders.AsNoTracking());

        var total = await matches.CountAsync(ct);
        // O resumo usa todas as colunas do pedido, e os itens não são carregados.
        var orders = await matches
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        return new PagedResult<OrderSummary>(
            orders.Select(OrderSummary.From).ToArray(), filter.Page, filter.PageSize, total);
    }

    // Só os filtros informados entram no SQL, para cada combinação poder usar o próprio índice.
    private static IQueryable<Order> Apply(OrderFilter filter, IQueryable<Order> orders)
    {
        if (filter.CustomerId is { } customerId)
            orders = orders.Where(order => order.CustomerId == customerId);
        if (filter.Status is { } status)
            orders = orders.Where(order => order.Status == status);
        if (filter.From is { } from)
            orders = orders.Where(order => order.CreatedAt >= from);
        if (filter.To is { } to)
            orders = orders.Where(order => order.CreatedAt <= to);

        return orders;
    }
}
