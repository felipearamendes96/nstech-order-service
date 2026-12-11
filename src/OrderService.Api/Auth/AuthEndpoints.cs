using Microsoft.AspNetCore.Http.HttpResults;
using OrderService.Api.Errors;
using OrderService.Application.Abstractions;

namespace OrderService.Api.Auth;

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapPost("/auth/token", IssueToken);

    private static Results<Ok<TokenResponse>, ProblemHttpResult> IssueToken(
        TokenRequest request, IAccessTokenIssuer issuer)
    {
        var token = issuer.TryIssue(request.Username, request.Password);
        if (token is null)
            return ApiProblem.Create(StatusCodes.Status401Unauthorized, "invalid_credentials", "Credencial inválida.");

        return TypedResults.Ok(new TokenResponse(token.Value, "Bearer", (int)token.Lifetime.TotalSeconds));
    }
}
