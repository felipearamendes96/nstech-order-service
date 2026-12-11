using System.Globalization;
using OrderService.Domain.Orders;

namespace OrderService.Api.Orders;

/// <summary>
/// Conversões de texto da URL, recebido como texto para o erro indicar o campo. Devolvem nulo quando o
/// texto não serve.
/// </summary>
internal static class RequestValues
{
    private const string DateOnlyFormat = "yyyy-MM-dd";

    // Fração de segundo e fuso são opcionais.
    private const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK";

    public static Guid? ParseId(string? text) =>
        Guid.TryParseExact(text, "D", out var id) ? id : null;

    public static int? ParseNumber(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    // Compara nomes em vez de usar Enum.TryParse, que aceitaria números e listas separadas por vírgula.
    public static OrderStatus? ParseStatus(string? text)
    {
        foreach (var status in Enum.GetValues<OrderStatus>())
        {
            if (string.Equals(text, status.ToString(), StringComparison.OrdinalIgnoreCase))
                return status;
        }

        return null;
    }

    /// <summary>Início de intervalo. Sem fuso, a data é UTC.</summary>
    public static DateTime? ParseFrom(string? text) =>
        ParseUtc(text, DateOnlyFormat) ?? ParseUtc(text, DateTimeFormat);

    /// <summary>Fim de intervalo. Só com data, vale até o último microssegundo do dia.</summary>
    public static DateTime? ParseTo(string? text) =>
        ParseUtc(text, DateOnlyFormat)?.AddTicks(TimeSpan.TicksPerDay - TimeSpan.TicksPerMicrosecond)
            ?? ParseUtc(text, DateTimeFormat);

    private static DateTime? ParseUtc(string? text, string format) =>
        DateTimeOffset.TryParseExact(
            text, format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value)
            ? value.UtcDateTime
            : null;
}
