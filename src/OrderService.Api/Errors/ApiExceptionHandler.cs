using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using OrderService.Application.Orders;
using OrderService.Domain;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Api.Errors;

/// <summary>Único ponto que traduz exceção para HTTP.</summary>
internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = Translate(exception);

        // Recusas 4xx são resultado esperado e não vão para o log.
        if (problem.StatusCode >= StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Falha ao atender a requisição");

        await problem.ExecuteAsync(httpContext);
        return true;
    }

    private static ProblemHttpResult Translate(Exception exception) => exception switch
    {
        BadHttpRequestException { InnerException: JsonException json } => InvalidJson(json),
        BadHttpRequestException { StatusCode: StatusCodes.Status400BadRequest } =>
            ApiProblem.InvalidRequest("body", "O corpo da requisição é obrigatório."),
        BadHttpRequestException badRequest => ApiProblem.FromStatusCode(badRequest.StatusCode),
        ValidationException validation => InvalidFields(validation),
        InvalidOrderException invalid => ApiProblem.InvalidRequest(invalid.Field, invalid.Message),
        ProductRefusalException refusal => ApiProblem.Create(
            StatusOf(refusal), refusal.Code, refusal.Message, ("productIds", refusal.ProductIds)),
        DomainException refusal => ApiProblem.Create(StatusOf(refusal), refusal.Code, refusal.Message),
        _ when DatabaseErrors.IsUnavailable(exception) => ApiProblem.Create(
            StatusCodes.Status503ServiceUnavailable,
            "service_unavailable",
            "Serviço temporariamente indisponível. Tente novamente."),
        _ => ApiProblem.Create(
            StatusCodes.Status500InternalServerError,
            "unexpected_error",
            "Falha inesperada. Tente novamente mais tarde."),
    };

    private static int StatusOf(DomainException refusal) => refusal switch
    {
        OrderNotFoundException => StatusCodes.Status404NotFound,
        ProductsNotFoundException or CurrencyMismatchException => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status409Conflict,
    };

    private static ProblemHttpResult InvalidFields(ValidationException exception) =>
        ApiProblem.InvalidRequest(exception.Errors
            .GroupBy(error => ToJsonName(error.PropertyName), error => error.ErrorMessage)
            .ToDictionary(field => field.Key, field => field.ToArray()));

    // "Items[0].Quantity" vira "items[0].quantity", como quem chamou escreveu.
    private static string ToJsonName(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));

    private static ProblemHttpResult InvalidJson(JsonException exception)
    {
        const string rootPrefix = "$.";

        return exception.Path?.StartsWith(rootPrefix, StringComparison.Ordinal) == true
            ? ApiProblem.InvalidRequest(
                exception.Path[rootPrefix.Length..], "O valor está ilegível ou tem o tipo errado.")
            : ApiProblem.InvalidRequest("body", "O corpo não é um JSON válido.");
    }
}
