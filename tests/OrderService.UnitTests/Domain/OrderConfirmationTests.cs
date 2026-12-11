using OrderService.Domain;
using OrderService.Domain.Orders;

namespace OrderService.UnitTests.Domain;

public class OrderConfirmationTests
{
    private readonly Catalog _catalog = new();

    [Fact]
    public void Confirmar_baixa_todos_os_itens()
    {
        var order = _catalog.Place((_catalog.A, 3), (_catalog.B, 2));

        order.Confirm(_catalog.All);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(7, _catalog.A.AvailableQuantity);
        Assert.Equal(3, _catalog.B.AvailableQuantity);
    }

    [Fact]
    public void Confirmar_de_novo_nao_baixa_outra_vez()
    {
        var order = _catalog.Place((_catalog.C, 1));
        order.Confirm(_catalog.All);

        order.Confirm(_catalog.All);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(0, _catalog.C.AvailableQuantity);
    }

    [Fact]
    public void Confirmar_pedido_cancelado_e_recusado()
    {
        var order = _catalog.Place((_catalog.A, 3));
        order.Cancel([]);

        var refusal = Assert.Throws<InvalidOrderTransitionException>(() => order.Confirm(_catalog.All));

        Assert.Equal("Não é possível confirmar um pedido na situação Canceled.", refusal.Message);
        Assert.Equal(OrderStatus.Canceled, order.Status);
        Assert.Equal(10, _catalog.A.AvailableQuantity);
    }

    [Fact]
    public void Falta_de_um_item_nao_baixa_nenhum_e_indica_todos_os_produtos_em_falta()
    {
        var order = _catalog.Place((_catalog.A, 2), (_catalog.B, 5), (_catalog.C, 1));
        _catalog.Place((_catalog.B, 1), (_catalog.C, 1)).Confirm(_catalog.All);

        var refusal = Assert.Throws<InsufficientStockException>(() => order.Confirm(_catalog.All));

        Assert.Equal([_catalog.B.Id, _catalog.C.Id], refusal.ProductIds);
        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal(10, _catalog.A.AvailableQuantity);
        Assert.Equal(4, _catalog.B.AvailableQuantity);
        Assert.Equal(0, _catalog.C.AvailableQuantity);
    }

    [Fact]
    public void Confirmar_sem_receber_um_produto_do_pedido_e_erro_de_programacao()
    {
        var order = _catalog.Place((_catalog.A, 1), (_catalog.B, 1));

        Assert.Throws<InvalidOperationException>(() => order.Confirm([_catalog.A]));

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal(10, _catalog.A.AvailableQuantity);
    }
}
