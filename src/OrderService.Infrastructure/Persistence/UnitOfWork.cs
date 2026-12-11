using System.Data;
using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;

namespace OrderService.Infrastructure.Persistence;

internal sealed class UnitOfWork(OrderDbContext db) : IUnitOfWork
{
    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        // READ COMMITTED: quem esperava um bloqueio recebe a versão mais nova da linha.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        var result = await work(ct);
        await db.SaveChangesAsync(ct);

        // A desistência de quem chamou não pode interromper a confirmação no meio.
        await transaction.CommitAsync(CancellationToken.None);
        return result;
    }
}
