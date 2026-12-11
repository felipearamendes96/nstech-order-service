using FluentValidation;
using OrderService.Api.Orders;
using OrderService.Domain.Orders;

namespace OrderService.Api.Validation;

/// <summary>As mensagens citam só a regra, nunca o valor enviado.</summary>
internal sealed class ListOrdersRequestValidator : AbstractValidator<ListOrdersRequest>
{
    private const string DateMessage = "Use uma data como 2026-12-09 ou 2026-12-09T18:00:00Z.";

    public ListOrdersRequestValidator()
    {
        RuleFor(request => request.CustomerId)
            .Must(text => IsEmpty(text) || RequestValues.ParseId(text) is not null)
            .WithMessage("O cliente deve ser um UUID.");

        RuleFor(request => request.Status)
            .Must(text => IsEmpty(text) || RequestValues.ParseStatus(text) is not null)
            .WithMessage($"Use uma destas situações: {string.Join(", ", Enum.GetNames<OrderStatus>())}.");

        RuleFor(request => request.From)
            .Must(text => IsEmpty(text) || RequestValues.ParseFrom(text) is not null)
            .WithMessage(DateMessage);

        RuleFor(request => request.To)
            .Must(text => IsEmpty(text) || RequestValues.ParseTo(text) is not null)
            .WithMessage(DateMessage);

        RuleFor(request => request.From)
            .Must((request, from) => !(RequestValues.ParseFrom(from) > RequestValues.ParseTo(request.To)))
            .WithMessage("O início do intervalo não pode vir depois do fim.");

        RuleFor(request => request.Page)
            .Cascade(CascadeMode.Stop)
            .Must(text => IsEmpty(text) || RequestValues.ParseNumber(text) >= 1)
            .WithMessage("A página deve ser um número a partir de 1.")
            .Must((request, _) => HasSupportedOffset(request))
            .WithMessage("A página passa do limite aceito.");

        RuleFor(request => request.PageSize)
            .Must(text => IsEmpty(text) || RequestValues.ParseNumber(text) is >= 1 and <= ListOrdersRequest.MaxPageSize)
            .WithMessage($"O tamanho da página deve ser um número de 1 a {ListOrdersRequest.MaxPageSize}.");
    }

    private static bool IsEmpty(string? text) => string.IsNullOrEmpty(text);

    // Calculado em long: em int, uma página muito alta viraria um deslocamento negativo.
    private static bool HasSupportedOffset(ListOrdersRequest request)
    {
        var filter = request.ToFilter();
        return (filter.Page - 1L) * Math.Min(filter.PageSize, ListOrdersRequest.MaxPageSize) <= int.MaxValue;
    }
}
