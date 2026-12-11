using OrderService.Application.Orders;

namespace OrderService.Api.Orders;

/// <summary>Parâmetros da URL como vieram. Vazio vale como não informado.</summary>
internal sealed record ListOrdersRequest(
    string? CustomerId, string? Status, string? From, string? To, string? Page, string? PageSize)
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    /// <summary>Só pode ser chamado depois da validação.</summary>
    public OrderFilter ToFilter() => new(
        RequestValues.ParseId(CustomerId),
        RequestValues.ParseStatus(Status),
        RequestValues.ParseFrom(From),
        RequestValues.ParseTo(To),
        RequestValues.ParseNumber(Page) ?? DefaultPage,
        RequestValues.ParseNumber(PageSize) ?? DefaultPageSize);
}
