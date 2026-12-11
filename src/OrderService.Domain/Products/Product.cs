namespace OrderService.Domain.Products;

public sealed class Product
{
    // Usado pelo EF Core.
    private Product()
    {
    }

    public Product(Guid id, decimal unitPrice, Currency currency, int availableQuantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(unitPrice);
        ArgumentOutOfRangeException.ThrowIfNegative(availableQuantity);

        Id = id;
        UnitPrice = unitPrice;
        Currency = currency;
        AvailableQuantity = availableQuantity;
    }

    public Guid Id { get; private set; }

    public decimal UnitPrice { get; private set; }

    public Currency Currency { get; private set; } = null!;

    public int AvailableQuantity { get; private set; }

    public bool CanSupply(int quantity) => quantity <= AvailableQuantity;

    public void Withdraw(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (!CanSupply(quantity))
            throw new InsufficientStockException([Id]);

        AvailableQuantity -= quantity;
    }

    public void Return(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        AvailableQuantity = checked(AvailableQuantity + quantity);
    }
}
