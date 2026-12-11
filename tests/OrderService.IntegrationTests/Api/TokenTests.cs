using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using OrderService.IntegrationTests.Support;

namespace OrderService.IntegrationTests.Api;

public class TokenTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Credencial_valida_recebe_token_com_validade_de_uma_hora()
    {
        var response = await Api.CreateClient().PostAsJsonAsync(
            "/auth/token", new { username = ApiFactory.Username, password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Bearer", body.GetProperty("tokenType").GetString());
        Assert.Equal(3600, body.GetProperty("expiresIn").GetInt32());

        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());
        Assert.Equal("HS256", token.Alg);
        Assert.Equal(ApiFactory.Username, token.Subject);
        Assert.Equal(TimeSpan.FromHours(1), token.ValidTo - token.ValidFrom);
    }

    [Fact]
    public async Task Credencial_valida_recebe_token_aceito_na_listagem()
    {
        var client = Api.CreateClient();
        var issued = await client.PostAsJsonAsync(
            "/auth/token", new { username = ApiFactory.Username, password = ApiFactory.Password });
        var body = await issued.Content.ReadFromJsonAsync<JsonElement>();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        var listed = await client.GetAsync("/orders");

        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
    }

    [Fact]
    public async Task Credencial_errada_ou_incompleta_recebe_sempre_a_mesma_resposta()
    {
        object[] credentials =
        [
            new { username = ApiFactory.Username, password = "errada" },
            new { username = "errado", password = ApiFactory.Password },
            new { username = "errado", password = "errada" },
            new { username = ApiFactory.Username },
            new { password = ApiFactory.Password },
            new { username = "", password = "" },
            new { },
        ];

        foreach (var credential in credentials)
        {
            var response = await Api.CreateClient().PostAsJsonAsync("/auth/token", credential);

            var body = await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
            Assert.Equal("Credencial inválida.", body.GetProperty("detail").GetString());
        }
    }
}
