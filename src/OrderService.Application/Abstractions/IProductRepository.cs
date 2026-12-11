using OrderService.Domain.Products;

namespace OrderService.Application.Abstractions;

public interface IProductRepository
{
    /// <summary>Só para leitura: alterar os produtos devolvidos não grava nada.</summary>
    Task<IReadOnlyList<Product>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>Lê os produtos e os bloqueia, sempre na mesma ordem, até o fim da transação.</summary>
    Task<IReadOnlyList<Product>> LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
