namespace OrderService.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Quanto a API espera pelo banco na subida antes de desistir.</summary>
    public int StartupTimeoutSeconds { get; set; } = 60;
}
