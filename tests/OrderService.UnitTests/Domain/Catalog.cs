using OrderService.Domain;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.UnitTests.Domain;

/// <summary>Produtos de exemplo recriados a cada teste.</summary>
internal sealed class Catalog
{
    public static readonly Currency Brl = Currency.FromCode("BRL");
    public static readonly Currency Usd = Currency.FromCode("USD");
    public static readonly DateTime Now = new(2026, 12, 9, 18, 20, 31, DateTimeKind.Utc);

    public Product A { get; } = new(Guid.NewGuid(), 10.00m, Brl, 10);
    public Product B { get; } = new(Guid.NewGuid(), 25.50m, Brl, 5);
    public Product C { get; } = new(Guid.NewGuid(), 100.00m, Brl, 1);
    public Product D { get; } = new(Guid.NewGuid(), 7.90m, Brl, 0);

    public Product[] All => [A, B, C, D];

    public Order Place(params (Product Product, int Quantity)[] lines) => Place(Brl, lines);

    public Order Place(Currency currency, params (Product Product, int Quantity)[] lines) =>
        PlaceLines(currency, lines.Select(line => new OrderLine(line.Product.Id, line.Quantity)).ToArray());

    public Order PlaceLines(Currency currency, params OrderLine[] lines) =>
        Order.Place(Guid.NewGuid(), Guid.NewGuid(), currency, lines, All, Now);
}
