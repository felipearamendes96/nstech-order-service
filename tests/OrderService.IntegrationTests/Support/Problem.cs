using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OrderService.IntegrationTests.Support;

internal static class Problem
{
    /// <summary>Confere o formato único de erro e devolve o corpo para as conferências do teste.</summary>
    public static async Task<JsonElement> AssertProblemAsync(
        this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.NotEmpty(body.GetProperty("type").GetString()!);
        Assert.NotEmpty(body.GetProperty("title").GetString()!);
        Assert.NotEmpty(body.GetProperty("detail").GetString()!);
        Assert.NotEmpty(body.GetProperty("traceId").GetString()!);
        return body;
    }

    /// <summary>Confere a recusa de entrada e que os campos indicados são exatamente estes.</summary>
    public static async Task AssertInvalidAsync(this HttpResponseMessage response, params string[] fields)
    {
        var body = await response.AssertProblemAsync(HttpStatusCode.BadRequest, "invalid_request");

        Assert.Equal(fields, body.GetProperty("errors").EnumerateObject().Select(error => error.Name));
    }
}
