using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace OrderService.Infrastructure.Auth;

/// <summary>A credencial única que pode pedir um token. Não há cadastro de usuários.</summary>
public sealed class DemoCredentialOptions
{
    public const string SectionName = "Auth";

    public string Username { get; set; } = "";

    public string Password { get; set; } = "";
}

/// <summary>As mensagens citam o nome da configuração, nunca o valor.</summary>
internal sealed class DemoCredentialOptionsValidator(IHostEnvironment environment)
    : IValidateOptions<DemoCredentialOptions>
{
    public ValidateOptionsResult Validate(string? name, DemoCredentialOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Username))
            failures.Add("Configure Auth:Username.");
        if (string.IsNullOrWhiteSpace(options.Password))
            failures.Add("Configure Auth:Password.");
        if (DevelopmentValue.IsForbidden(options.Password, environment))
            failures.Add("Auth:Password usa o valor de desenvolvimento. Configure uma senha própria.");

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}
