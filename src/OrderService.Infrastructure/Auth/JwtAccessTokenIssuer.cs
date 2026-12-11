using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OrderService.Application.Abstractions;

namespace OrderService.Infrastructure.Auth;

internal sealed class JwtAccessTokenIssuer(
    IOptions<JwtOptions> jwtOptions,
    IOptions<DemoCredentialOptions> credentialOptions,
    TimeProvider clock) : IAccessTokenIssuer
{
    public AccessToken? TryIssue(string? username, string? password)
    {
        var credential = credentialOptions.Value;

        // "&" em vez de "&&": os dois são sempre comparados, para o tempo não indicar qual falhou.
        if (!(Matches(username, credential.Username) & Matches(password, credential.Password)))
            return null;

        var jwt = jwtOptions.Value;
        var lifetime = TimeSpan.FromMinutes(jwt.ExpirationMinutes);
        var now = clock.GetUtcNow().UtcDateTime;

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + lifetime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = credential.Username,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
            SigningCredentials = new SigningCredentials(jwt.CreateSecurityKey(), JwtOptions.Algorithm),
        });

        return new AccessToken(token, lifetime);
    }

    // O resumo iguala os tamanhos, exigência da comparação em tempo fixo.
    private static bool Matches(string? supplied, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(supplied ?? "")),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
