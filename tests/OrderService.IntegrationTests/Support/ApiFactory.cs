using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrderService.Application.Abstractions;
using OrderService.Infrastructure.Persistence;

namespace OrderService.IntegrationTests.Support;

/// <summary>
/// A API em memória, fora do ambiente de desenvolvimento e com chave e credencial próprias: prova que
/// ela não depende dos valores publicados no repositório.
/// </summary>
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string Username = "integration-user";
    public const string Password = "integration-password";
    public const string SigningKey = "integration-tests-signing-key-with-more-than-48-bytes";

    public string Environment { get; init; } = "Testing";

    /// <summary>Configurações que substituem as do teste.</summary>
    public Dictionary<string, string> Settings { get; init; } = [];

    public LogCapture Logs { get; } = new();

    public QueryCounter Queries { get; } = new();

    public HttpClient CreateAuthenticatedClient()
    {
        var client = CreateClient();
        var token = Services.GetRequiredService<IAccessTokenIssuer>().TryIssue(Username, Password)!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);
        builder.UseSetting("ConnectionStrings:OrderDb", connectionString);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Auth:Username", Username);
        builder.UseSetting("Auth:Password", Password);
        foreach (var (name, value) in Settings)
            builder.UseSetting(name, value);

        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureServices(services =>
            services.ConfigureDbContext<OrderDbContext>(options => options.AddInterceptors(Queries)));
    }
}
