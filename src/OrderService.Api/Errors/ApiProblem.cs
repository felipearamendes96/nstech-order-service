using Microsoft.AspNetCore.Http.HttpResults;

namespace OrderService.Api.Errors;

/// <summary>Formato único de erro: <c>application/problem+json</c> com um <c>code</c> estável.</summary>
internal static class ApiProblem
{
    public static ProblemHttpResult Create(
        int status, string code, string detail, params (string Name, object Value)[] extensions)
    {
        var fields = new Dictionary<string, object?> { ["code"] = code };
        foreach (var (name, value) in extensions)
            fields[name] = value;

        return TypedResults.Problem(detail, statusCode: status, extensions: fields);
    }

    public static ProblemHttpResult InvalidRequest(IDictionary<string, string[]> errors) =>
        Create(
            StatusCodes.Status400BadRequest,
            "invalid_request",
            "A requisição tem campos inválidos.",
            ("errors", errors));

    public static ProblemHttpResult InvalidRequest(string field, string message) =>
        InvalidRequest(new Dictionary<string, string[]> { [field] = [message] });

    /// <summary>Recusas do próprio protocolo, que o ASP.NET Core devolve sem corpo.</summary>
    public static ProblemHttpResult FromStatusCode(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => Create(status, "unauthenticated", "Acesso não autenticado."),
        StatusCodes.Status404NotFound => Create(status, "route_not_found", "Rota não encontrada."),
        StatusCodes.Status405MethodNotAllowed =>
            Create(status, "method_not_allowed", "Método não permitido nesta rota."),
        StatusCodes.Status413PayloadTooLarge =>
            Create(status, "payload_too_large", "O corpo da requisição passa do tamanho aceito."),
        StatusCodes.Status415UnsupportedMediaType =>
            Create(status, "unsupported_media_type", "Envie o corpo como application/json."),
        _ => Create(status, "request_rejected", "A requisição foi recusada."),
    };
}
