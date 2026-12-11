using OrderService.Domain.Orders;

namespace OrderService.UnitTests.Domain;

public class OrderCancellationTests
{
    private readonly Catalog _catalog = new();

    [Fact]
    public void Cancelar_pedido_confirmado_devolve_o_que_baixou()
    {
        var order = _catalog.Place((_catalog.A, 3), (_catalog.B, 2));
        order.Confirm(_catalog.All);

        order.Cancel(_catalog.All);

        Assert.Equal(OrderStatus.Canceled, order.Status);
        Assert.Equal(10, _catalog.A.AvailableQuantity);
        Assert.Equal(5, _catalog.B.AvailableQuantity);
    }

    [Fact]
    public void Cancelar_pedido_Placed_nao_altera_estoque()
    {
        var order = _catalog.Place((_catalog.A, 3));

        order.Cancel(_catalog.All);

        Assert.Equal(OrderStatus.Canceled, order.Status);
        Assert.Equal(10, _catalog.A.AvailableQuantity);
    }

    [Fact]
    public void Cancelar_de_novo_nao_devolve_outra_vez()
    {
        var order = _catalog.Place((_catalog.A, 3));
        order.Confirm(_catalog.All);
        order.Cancel(_catalog.All);

        order.Cancel(_catalog.All);

        Assert.Equal(OrderStatus.Canceled, order.Status);
        Assert.Equal(10, _catalog.A.AvailableQuantity);
    }
}
