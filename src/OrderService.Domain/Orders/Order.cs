using OrderService.Domain.Products;

namespace OrderService.Domain.Orders;

public sealed class Order
{
    private readonly List<OrderItem> _items = [];

    // Usado pelo EF Core.
    private Order()
    {
    }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public OrderStatus Status { get; private set; }

    public Currency Currency { get; private set; } = null!;

    public decimal Total { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    public IReadOnlyCollection<Guid> ProductIds => _items.Select(item => item.ProductId).ToArray();

    /// <summary>
    /// Cria o pedido com os preços do catálogo. Confere o estoque, mas não o altera:
    /// só a confirmação baixa.
    /// </summary>
    public static Order Place(
        Guid id,
        Guid customerId,
        Currency currency,
        IReadOnlyCollection<OrderLine> lines,
        IReadOnlyCollection<Product> catalog,
        DateTime createdAtUtc)
    {
        var quantities = SumByProduct(lines);
        var products = catalog.ToDictionary(product => product.Id);

        EnsureProductsExist(quantities.Keys, products);
        EnsureSameCurrency(currency, quantities.Keys.Select(productId => products[productId]));
        EnsureStock(quantities.Select(line => (products[line.Key], line.Value)));

        var order = new Order
        {
            Id = id,
            CustomerId = customerId,
            Status = OrderStatus.Placed,
            Currency = currency,
            CreatedAt = TruncateToMicroseconds(createdAtUtc),
        };
        order._items.AddRange(quantities.Select(line =>
            new OrderItem(line.Key, products[line.Key].UnitPrice, line.Value)));
        order.Total = order._items.Sum(item => item.UnitPrice * item.Quantity);

        return order;
    }

    /// <summary>Baixa o estoque de todos os itens ou de nenhum. Repetir não tem efeito.</summary>
    public void Confirm(IReadOnlyCollection<Product> products)
    {
        if (Status == OrderStatus.Confirmed)
            return;
        if (Status != OrderStatus.Placed)
            throw new InvalidOrderTransitionException("confirmar", Status);

        var stock = MatchItems(products);
        EnsureStock(stock);

        foreach (var (product, quantity) in stock)
            product.Withdraw(quantity);

        Status = OrderStatus.Confirmed;
    }

    /// <summary>Devolve o que a confirmação baixou, se houve. Repetir não tem efeito.</summary>
    public void Cancel(IReadOnlyCollection<Product> products)
    {
        if (Status == OrderStatus.Canceled)
            return;
        if (Status is not (OrderStatus.Placed or OrderStatus.Confirmed))
            throw new InvalidOrderTransitionException("cancelar", Status);

        if (Status == OrderStatus.Confirmed)
        {
            foreach (var (product, quantity) in MatchItems(products))
                product.Return(quantity);
        }

        Status = OrderStatus.Canceled;
    }

    private static Dictionary<Guid, int> SumByProduct(IReadOnlyCollection<OrderLine> lines)
    {
        if (lines.Count == 0)
            throw new InvalidOrderException("items", "O pedido deve ter ao menos um item.");
        if (lines.Any(line => line.Quantity <= 0))
            throw new InvalidOrderException("items", "A quantidade de cada item deve ser maior que zero.");

        // Soma em long: em int, o estouro viraria um número negativo e passaria na conferência do estoque.
        var sums = lines
            .GroupBy(line => line.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(line => (long)line.Quantity));
        if (sums.Values.Any(sum => sum > int.MaxValue))
            throw new InvalidOrderException("items", "A quantidade somada de um produto passa do limite aceito.");

        return sums.ToDictionary(sum => sum.Key, sum => (int)sum.Value);
    }

    private static void EnsureProductsExist(IEnumerable<Guid> productIds, Dictionary<Guid, Product> products)
    {
        var missing = productIds.Where(productId => !products.ContainsKey(productId)).ToArray();
        if (missing.Length > 0)
            throw new ProductsNotFoundException(missing);
    }

    private static void EnsureSameCurrency(Currency currency, IEnumerable<Product> products)
    {
        var mismatched = products.Where(product => product.Currency != currency).ToArray();
        if (mismatched.Length > 0)
        {
            throw new CurrencyMismatchException(
                currency,
                mismatched.Select(product => product.Currency).Distinct(),
                mismatched.Select(product => product.Id).ToArray());
        }
    }

    private static void EnsureStock(IEnumerable<(Product Product, int Quantity)> stock)
    {
        var insufficient = stock
            .Where(entry => !entry.Product.CanSupply(entry.Quantity))
            .Select(entry => entry.Product.Id)
            .ToArray();
        if (insufficient.Length > 0)
            throw new InsufficientStockException(insufficient);
    }

    private (Product Product, int Quantity)[] MatchItems(IReadOnlyCollection<Product> products) =>
        _items
            .Select(item => (
                products.FirstOrDefault(product => product.Id == item.ProductId)
                    ?? throw new InvalidOperationException($"O produto {item.ProductId} do pedido não foi carregado."),
                item.Quantity))
            .ToArray();

    // É a precisão do Postgres. Sem o corte, a resposta da criação teria uma data diferente da gravada.
    private static DateTime TruncateToMicroseconds(DateTime value) =>
        value.AddTicks(-(value.Ticks % TimeSpan.TicksPerMicrosecond));
}
