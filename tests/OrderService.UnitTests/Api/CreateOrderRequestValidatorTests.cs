using OrderService.Api.Orders;
using OrderService.Api.Validation;

namespace OrderService.UnitTests.Api;

public class CreateOrderRequestValidatorTests
{
    private readonly CreateOrderRequestValidator _validator = new();

    [Fact]
    public void Pedido_bem_formado_e_aceito()
    {
        var request = new CreateOrderRequest(
            Guid.NewGuid(), "brl", [new CreateOrderItemRequest(Guid.NewGuid(), 1)]);

        Assert.True(_validator.Validate(request).IsValid);
    }

    [Fact]
    public void Todos_os_campos_com_problema_sao_informados_de_uma_vez()
    {
        var request = new CreateOrderRequest(
            Guid.Empty,
            "REAL",
            [
                new CreateOrderItemRequest(null, 1),
                new CreateOrderItemRequest(Guid.NewGuid(), 0),
                null,
                new CreateOrderItemRequest(null, null),
            ]);

        var fields = _validator.Validate(request).Errors.Select(error => error.PropertyName);

        Assert.Equal(
            [
                "CustomerId",
                "Currency",
                "Items[0].ProductId",
                "Items[1].Quantity",
                "Items[2]",
                "Items[3].ProductId",
                "Items[3].Quantity",
            ],
            fields);
    }

    [Fact]
    public void No_limite_de_itens_cada_item_com_problema_e_informado()
    {
        var errors = _validator.Validate(RequestWithEmptyItems(1_000)).Errors;

        Assert.Equal(2_000, errors.Count);
        Assert.Equal("Items[999].Quantity", errors[^1].PropertyName);
    }

    [Theory]
    [InlineData(1_001)]
    [InlineData(200_000)]
    public void Acima_do_limite_ha_uma_so_mensagem_e_os_itens_nao_sao_validados(int count)
    {
        var error = Assert.Single(_validator.Validate(RequestWithEmptyItems(count)).Errors);

        Assert.Equal("Items", error.PropertyName);
        Assert.Equal("Informe no máximo 1000 itens.", error.ErrorMessage);
    }

    private static CreateOrderRequest RequestWithEmptyItems(int count) =>
        new(Guid.NewGuid(), "BRL", Enumerable.Repeat(new CreateOrderItemRequest(null, null), count).ToArray());
}
