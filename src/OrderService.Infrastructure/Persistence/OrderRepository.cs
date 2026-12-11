using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Domain.Orders;

namespace OrderService.Infrastructure.Persistence;

internal sealed class OrderRepository(OrderDbContext db) : IOrderRepository
{
    public void Add(Order order) => db.Orders.Add(order);

    // Não componha esta consulta (Where, Include, SingleOrDefault…): o EF a embrulharia em uma subconsulta.
    // E não leia o pedido antes dela na mesma chamada: o EF devolveria o valor antigo que tem em memória.
    public async Task<Order?> LockAsync(Guid id, CancellationToken ct)
    {
        var locked = await db.Orders
            .FromSql($"SELECT * FROM orders WHERE id = {id} FOR NO KEY UPDATE")
            .ToListAsync(ct);
        if (locked.Count == 0)
            return null;

        // Os itens nunca mudam depois da criação, então não precisam de bloqueio.
        await db.Entry(locked[0]).Collection(order => order.Items).LoadAsync(ct);
        return locked[0];
    }
}
