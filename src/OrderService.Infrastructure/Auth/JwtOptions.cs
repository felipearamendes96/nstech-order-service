using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace OrderService.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Único algoritmo emitido e aceito.</summary>
    public const string Algorithm = SecurityAlgorithms.HmacSha256;

    public string SigningKey { get; set; } = "";

    public string Issuer { get; set; } = "order-service";

    public string Audience { get; set; } = "order-service-clients";

    public int ExpirationMinutes { get; set; } = 60;

    public SymmetricSecurityKey CreateSecurityKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

/// <summary>As mensagens citam o nome da configuração, nunca o valor.</summary>
internal sealed class JwtOptionsValidator(IHostEnvironment environment) : IValidateOptions<JwtOptions>
{
    private const int MinimumKeyBytes = 32;

    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var failures = new List<string>();

        if (Encoding.UTF8.GetByteCount(options.SigningKey) < MinimumKeyBytes)
            failures.Add($"Configure Jwt:SigningKey com ao menos {MinimumKeyBytes} bytes.");
        if (DevelopmentValue.IsForbidden(options.SigningKey, environment))
            failures.Add("Jwt:SigningKey usa o valor de desenvolvimento. Configure uma chave própria.");
        if (string.IsNullOrWhiteSpace(options.Issuer))
            failures.Add("Configure Jwt:Issuer.");
        if (string.IsNullOrWhiteSpace(options.Audience))
            failures.Add("Configure Jwt:Audience.");
        if (options.ExpirationMinutes <= 0)
            failures.Add("Jwt:ExpirationMinutes deve ser maior que zero.");

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}
