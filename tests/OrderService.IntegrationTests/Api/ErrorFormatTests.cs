using System.Net;
using System.Text;
using OrderService.IntegrationTests.Support;

namespace OrderService.IntegrationTests.Api;

public class ErrorFormatTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Theory]
    [InlineData("/auth/token", "{ \"username\": ", "username")]
    [InlineData("/auth/token", "isto não é JSON", "body")]
    [InlineData("/auth/token", "[]", "body")]
    [InlineData("/auth/token", "null", "body")]
    [InlineData("/auth/token", "", "body")]
    [InlineData("/auth/token", "{ \"username\": 1 }", "username")]
    [InlineData("/orders", "", "body")]
    [InlineData("/orders", "{ \"customerId\": \"123\" }", "customerId")]
    [InlineData("/orders", "{ \"items\": {} }", "items")]
    [InlineData("/orders", "{ \"items\": [{ \"quantity\": 1.5 }] }", "items[0].quantity")]
    [InlineData("/orders", "{ \"items\": [{ \"quantity\": 2147483648 }] }", "items[0].quantity")]
    public async Task Erros_do_framework_usam_o_formato_unico(string route, string body, string field)
    {
        var response = await Client.PostAsync(
            route, new StringContent(body, Encoding.UTF8, "application/json"));

        await response.AssertInvalidAsync(field);
    }

    [Fact]
    public async Task Recusas_do_protocolo_usam_o_formato_unico()
    {
        var unknownRoute = await Client.GetAsync("/nao-existe");
        var wrongMethod = await Client.GetAsync("/auth/token");
        var wrongMediaType = await Client.PostAsync("/auth/token", new StringContent("texto"));

        await unknownRoute.AssertProblemAsync(HttpStatusCode.NotFound, "route_not_found");
        await wrongMethod.AssertProblemAsync(HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await wrongMediaType.AssertProblemAsync(HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }
}
