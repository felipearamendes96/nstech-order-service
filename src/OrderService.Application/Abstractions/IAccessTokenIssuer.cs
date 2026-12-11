namespace OrderService.Application.Abstractions;

public interface IAccessTokenIssuer
{
    /// <summary>Devolve nulo para qualquer falha de credencial, sem indicar qual parte falhou.</summary>
    AccessToken? TryIssue(string? username, string? password);
}

public sealed record AccessToken(string Value, TimeSpan Lifetime);
