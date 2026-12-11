using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OrderService.Infrastructure.Auth;

namespace OrderService.Api.Auth;

internal static class AuthenticationSetup
{
    public static IServiceCollection AddTokenAuthentication(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.SectionName).ValidateOnStart();
        services.AddOptions<DemoCredentialOptions>()
            .BindConfiguration(DemoCredentialOptions.SectionName)
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) => Configure(bearer, jwt.Value));
        services.AddAuthorization();

        return services;
    }

    private static void Configure(JwtBearerOptions bearer, JwtOptions jwt)
    {
        bearer.MapInboundClaims = false;
        // O cabeçalho do 401 não explica por que o token foi recusado.
        bearer.IncludeErrorDetails = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.CreateSecurityKey(),
            ValidAlgorithms = [JwtOptions.Algorithm],
            // A mesma API emite e confere, então não é preciso tolerar diferença de relógio.
            ClockSkew = TimeSpan.Zero,
        };
    }
}
