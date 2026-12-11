using Microsoft.Extensions.Hosting;

namespace OrderService.Infrastructure.Auth;

/// <summary>
/// Os valores publicados no repositório começam com este prefixo e só valem em desenvolvimento.
/// </summary>
internal static class DevelopmentValue
{
    private const string Prefix = "dev-only-";

    public static bool IsForbidden(string value, IHostEnvironment environment) =>
        !environment.IsDevelopment() && value.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
}
