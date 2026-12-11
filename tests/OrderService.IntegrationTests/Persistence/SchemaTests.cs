using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Domain;
using OrderService.Domain.Orders;
using OrderService.Infrastructure.Persistence;
using OrderService.IntegrationTests.Support;

namespace OrderService.IntegrationTests.Persistence;

public class SchemaTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Banco_recusa_estoque_negativo()
    {
        await using var db = Postgres.CreateDbContext();

        var refusal = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE products SET available_quantity = -1 WHERE id = {SampleProducts.A}"));

        Assert.Equal("ck_products_available_quantity", refusal.ConstraintName);
    }

    [Fact]
    public async Task Banco_recusa_item_com_quantidade_zero()
    {
        await using var db = Postgres.CreateDbContext();
        var order = await SaveOrderAsync(db);

        var refusal = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"INSERT INTO order_items (order_id, product_id, unit_price, quantity) VALUES ({order.Id}, {SampleProducts.C}, 1, 0)"));

        Assert.Equal("ck_order_items_quantity", refusal.ConstraintName);
    }

    [Fact]
    public async Task Banco_recusa_o_mesmo_produto_duas_vezes_no_pedido()
    {
        await using var db = Postgres.CreateDbContext();
        var order = await SaveOrderAsync(db);

        var refusal = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"INSERT INTO order_items (order_id, product_id, unit_price, quantity) VALUES ({order.Id}, {SampleProducts.A}, 1, 1)"));

        Assert.Equal("pk_order_items", refusal.ConstraintName);
    }

    [Fact]
    public async Task Pedido_gravado_e_lido_mantem_todos_os_valores()
    {
        await using var writing = Postgres.CreateDbContext();
        var saved = await SaveOrderAsync(writing);

        await using var reading = Postgres.CreateDbContext();
        var read = await reading.Orders.Include(order => order.Items).SingleAsync();

        Assert.Equivalent(saved, read, strict: true);
        Assert.Equal(2, read.Items.Count);
        Assert.Equal(DateTimeKind.Utc, read.CreatedAt.Kind);
    }

    [Fact]
    public async Task Carga_de_exemplo_cria_so_o_que_falta_e_nao_altera_estoque_existente()
    {
        await using var db = Postgres.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM products WHERE id = {SampleProducts.B}");
        await db.Database.ExecuteSqlAsync($"UPDATE products SET available_quantity = 7 WHERE id = {SampleProducts.A}");

        await SampleProducts.InsertMissingAsync(db, CancellationToken.None);

        var stock = await db.Products.ToDictionaryAsync(product => product.Id, product => product.AvailableQuantity);
        Assert.Equal(5, stock.Count);
        Assert.Equal(7, stock[SampleProducts.A]);
        Assert.Equal(5, stock[SampleProducts.B]);
    }

    private static async Task<Order> SaveOrderAsync(OrderDbContext db)
    {
        var order = Order.Place(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Currency.FromCode("BRL"),
            [new OrderLine(SampleProducts.A, 3), new OrderLine(SampleProducts.B, 2)],
            await db.Products.AsNoTracking().ToListAsync(),
            DateTime.UtcNow);
        db.Add(order);
        await db.SaveChangesAsync();
        return order;
    }
}
