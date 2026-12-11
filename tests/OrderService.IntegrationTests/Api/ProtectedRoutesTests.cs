using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OrderService.IntegrationTests.Support;
using static OrderService.Infrastructure.Persistence.SampleProducts;

namespace OrderService.IntegrationTests.Api;

public class ProtectedRoutesTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly (string Method, string Route)[] Routes =
    [
        ("POST", "/orders"),
        ("GET", "/orders"),
        ("GET", "/orders/{id}"),
        ("POST", "/orders/{id}/confirm"),
        ("POST", "/orders/{id}/cancel"),
    ];

    public static TheoryData<string, string, string> RefusedCalls()
    {
        var calls = new TheoryData<string, string, string>();
        foreach (var (method, route) in Routes)
        {
            calls.Add(method, route, "ausente");
            calls.Add(method, route, "adulterado");
            calls.Add(method, route, "vencido");
        }

        return calls;
    }

    [Theory]
    [MemberData(nameof(RefusedCalls))]
    public async Task Rota_de_pedido_recusa_token_ausente_adulterado_ou_vencido(
        string method, string route, string problem)
    {
        var order = await CreateOrderAsync((A, 3));
        var token = problem switch
        {
            "adulterado" => Tampered(),
            "vencido" => CreateToken(expires: DateTime.UtcNow.AddSeconds(-1)),
            _ => null,
        };

        var response = await SendAsync(method, route.Replace("{id}", order.Id.ToString()), token);

        var body = await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "unauthenticated");
        Assert.Equal("Acesso não autenticado.", body.GetProperty("detail").GetString());
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
        Assert.Equal(1, await OrderCountAsync());
        Assert.Equal(10, await StockAsync(A));
        Assert.Equal("Placed", await StatusAsync(order.Id));
    }

    /// <summary>Sem este teste, os tokens recusados acima poderiam estar errados por outro motivo.</summary>
    [Fact]
    public async Task Token_montado_pelo_teste_e_aceito_quando_esta_correto()
    {
        var order = await CreateOrderAsync((A, 1));

        var response = await SendAsync("GET", $"/orders/{order.Id}", CreateToken());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Token_de_outra_origem_e_recusado()
    {
        string[] tokens =
        [
            CreateToken(key: "another-signing-key-with-enough-bytes-000"),
            CreateToken(issuer: "outro-emissor"),
            CreateToken(audience: "outro-publico"),
            CreateToken(algorithm: SecurityAlgorithms.HmacSha384),
        ];

        foreach (var token in tokens)
        {
            var response = await SendAsync("GET", $"/orders/{Guid.NewGuid()}", token);

            await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "unauthenticated");
        }
    }

    private Task<HttpResponseMessage> SendAsync(string method, string url, string? token)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return Api.CreateClient().SendAsync(request);
    }

    /// <summary>Conteúdo de um token com a assinatura de outro.</summary>
    private static string Tampered()
    {
        var content = CreateToken(subject: "outra-pessoa");
        var signature = CreateToken();
        return content[..content.LastIndexOf('.')] + signature[signature.LastIndexOf('.')..];
    }

    private static string CreateToken(
        string subject = ApiFactory.Username,
        string key = ApiFactory.SigningKey,
        string issuer = "order-service",
        string audience = "order-service-clients",
        string algorithm = SecurityAlgorithms.HmacSha256,
        DateTime? expires = null)
    {
        var expiration = expires ?? DateTime.UtcNow.AddMinutes(5);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = expiration.AddHours(-1),
            NotBefore = expiration.AddHours(-1),
            Expires = expiration,
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = subject },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), algorithm),
        });
    }
}
