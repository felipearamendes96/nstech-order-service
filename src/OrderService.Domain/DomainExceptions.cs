using OrderService.Domain.Orders;

namespace OrderService.Domain;

/// <summary>Recusa de negócio. <see cref="Code"/> é estável e faz parte do contrato da API.</summary>
public abstract class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Recusa causada por um ou mais produtos do pedido.</summary>
public abstract class ProductRefusalException(string code, string message, IReadOnlyCollection<Guid> productIds)
    : DomainException(code, $"{message}: {string.Join(", ", productIds)}.")
{
    public IReadOnlyCollection<Guid> ProductIds { get; } = productIds;
}

public sealed class InvalidOrderException(string field, string message)
    : DomainException("invalid_request", message)
{
    public string Field { get; } = field;
}

public sealed class ProductsNotFoundException(IReadOnlyCollection<Guid> productIds)
    : ProductRefusalException("product_not_found", "Produto não encontrado", productIds);

public sealed class CurrencyMismatchException(
    Currency orderCurrency, IEnumerable<Currency> productCurrencies, IReadOnlyCollection<Guid> productIds)
    : ProductRefusalException(
        "currency_mismatch",
        $"O pedido está em {orderCurrency}, mas há produto com preço em {string.Join(", ", productCurrencies)}",
        productIds);

public sealed class InsufficientStockException(IReadOnlyCollection<Guid> productIds)
    : ProductRefusalException("insufficient_stock", "Estoque insuficiente para", productIds);

public sealed class InvalidOrderTransitionException(string action, OrderStatus currentStatus)
    : DomainException("invalid_transition", $"Não é possível {action} um pedido na situação {currentStatus}.");
