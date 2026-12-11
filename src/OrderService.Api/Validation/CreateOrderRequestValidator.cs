using FluentValidation;
using OrderService.Api.Orders;
using OrderService.Domain;

namespace OrderService.Api.Validation;

/// <summary>As mensagens citam só a regra, nunca o valor enviado.</summary>
internal sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    /// <summary>Conta as linhas enviadas, antes de somar produtos repetidos.</summary>
    private const int MaxItems = 1000;

    public CreateOrderRequestValidator()
    {
        RuleFor(request => request.CustomerId)
            .Must(customerId => customerId is not null && customerId != Guid.Empty)
            .WithMessage("Informe o cliente com um UUID que não seja zerado.");

        RuleFor(request => request.Currency)
            .Must(Currency.IsValidCode)
            .WithMessage("Informe a moeda com três letras, como BRL.");

        RuleFor(request => request.Items)
            .NotEmpty()
            .WithMessage("Informe ao menos um item.")
            .Must(HasAllowedCount)
            .WithMessage($"Informe no máximo {MaxItems} itens.");

        // Acima do limite, os itens não são percorridos: cada um inválido gera mensagens próprias, e uma
        // lista que cabe no corpo de 1 MB chegava a esgotar a memória.
        When(request => HasAllowedCount(request.Items), () =>
            RuleForEach(request => request.Items)
                .NotNull()
                .WithMessage("O item não pode ser nulo.")
                .ChildRules(item =>
                {
                    item.RuleFor(line => line!.ProductId)
                        .NotNull()
                        .WithMessage("Informe o produto.");
                    item.RuleFor(line => line!.Quantity)
                        .Must(quantity => quantity > 0)
                        .WithMessage("A quantidade deve ser maior que zero.");
                }));
    }

    private static bool HasAllowedCount(IReadOnlyList<CreateOrderItemRequest?>? items) =>
        items is null || items.Count <= MaxItems;
}
