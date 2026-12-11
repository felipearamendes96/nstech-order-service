using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderService.Application.Abstractions;
using OrderService.Infrastructure.Auth;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registra persistência e emissão de token. Quem chama liga <see cref="JwtOptions"/>,
    /// <see cref="DemoCredentialOptions"/> e <see cref="DatabaseOptions"/> à configuração.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddSingleton<IValidateOptions<DemoCredentialOptions>, DemoCredentialOptionsValidator>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        // A conexão é lida dentro da função para os testes poderem trocá-la.
        services.AddDbContext<OrderDbContext>((provider, options) => options.UseNpgsql(
            provider.GetRequiredService<IConfiguration>().GetConnectionString("OrderDb")
                ?? throw new InvalidOperationException("Configure ConnectionStrings:OrderDb.")));
        services.AddHostedService<DatabaseInitializer>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IOrderQueries, OrderQueries>();

        return services;
    }
}
