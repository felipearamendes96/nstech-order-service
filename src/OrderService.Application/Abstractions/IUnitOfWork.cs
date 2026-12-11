namespace OrderService.Application.Abstractions;

public interface IUnitOfWork
{
    /// <summary>Grava tudo o que <paramref name="work"/> alterou, ou nada se ele lançar exceção.</summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct);
}
