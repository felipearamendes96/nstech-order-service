using Microsoft.EntityFrameworkCore;

namespace OrderService.Infrastructure.Persistence;

/// <summary>Produtos de exemplo, com identificadores fixos publicados no README.</summary>
public static class SampleProducts
{
    public static readonly Guid A = new("0a000000-0000-4000-8000-000000000001");
    public static readonly Guid B = new("0a000000-0000-4000-8000-000000000002");
    public static readonly Guid C = new("0a000000-0000-4000-8000-000000000003");
    public static readonly Guid D = new("0a000000-0000-4000-8000-000000000004");
    public static readonly Guid E = new("0a000000-0000-4000-8000-000000000005");

    /// <summary>
    /// Cria só os que faltam, em um comando. Produto existente não muda, para reiniciar não desfazer
    /// baixas de estoque, e duas instâncias podem subir juntas.
    /// </summary>
    public static Task InsertMissingAsync(OrderDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO products (id, unit_price, currency, available_quantity)
             VALUES ({A}, 10.00, 'BRL', 10),
                    ({B}, 25.50, 'BRL', 5),
                    ({C}, 100.00, 'BRL', 1),
                    ({D}, 7.90, 'BRL', 0),
                    ({E}, 15.00, 'USD', 10)
             ON CONFLICT (id) DO NOTHING
             """,
            ct);
}
