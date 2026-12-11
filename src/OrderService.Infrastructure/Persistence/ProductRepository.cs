using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Domain.Products;

namespace OrderService.Infrastructure.Persistence;

internal sealed class ProductRepository(OrderDbContext db) : IProductRepository
{
    public async Task<IReadOnlyList<Product>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Products.AsNoTracking().Where(product => ids.Contains(product.Id)).ToListAsync(ct);

    // O ORDER BY precisa estar no SQL: o Postgres ordena e só então bloqueia, linha a linha. É o que impede
    // dois pedidos com os mesmos produtos de travarem um ao outro.
    // NO KEY UPDATE, e não UPDATE: o segundo faria a criação de pedidos esperar as confirmações.
    // Vale aqui o mesmo cuidado de OrderRepository.LockAsync: não componha nem leia os produtos antes.
    public async Task<IReadOnlyList<Product>> LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Products
            .FromSql($"SELECT * FROM products WHERE id = ANY({ids.ToArray()}) ORDER BY id FOR NO KEY UPDATE")
            .ToListAsync(ct);
}
