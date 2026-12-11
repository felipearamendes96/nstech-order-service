using System.Data.Common;

namespace OrderService.Infrastructure.Persistence;

public static class DatabaseErrors
{
    /// <summary>
    /// Indica se a falha é de indisponibilidade do banco. Percorre as causas internas porque o EF
    /// embrulha a exceção original.
    /// </summary>
    public static bool IsUnavailable(Exception exception)
    {
        for (var cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is DbException { IsTransient: true } or TimeoutException)
                return true;
        }

        return false;
    }
}
