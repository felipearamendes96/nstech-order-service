namespace OrderService.Api.Auth;

/// <summary>Campos opcionais de propósito: credencial incompleta recebe a mesma resposta que a errada.</summary>
internal sealed record TokenRequest(string? Username, string? Password);

internal sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn);
