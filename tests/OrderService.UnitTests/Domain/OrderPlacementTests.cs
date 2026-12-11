using OrderService.Domain;
using OrderService.Domain.Orders;

namespace OrderService.UnitTests.Domain;

public class OrderPlacementTests
{
    private readonly Catalog _catalog = new();

    [Fact]
    public void Pedido_nasce_Placed_com_preco_do_catalogo_e_total_exato()
    {
        var id = Guid.NewGuid();
        var customerId = Guid.NewGuid();

        var order = Order.Place(
            id,
            customerId,
            Catalog.Brl,
            [new OrderLine(_catalog.A.Id, 3), new OrderLine(_catalog.B.Id, 2)],
            _catalog.All,
            Catalog.Now);

        Assert.Equal(id, order.Id);
        Assert.Equal(customerId, order.CustomerId);
        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal(Catalog.Brl, order.Currency);
        Assert.Equal(Catalog.Now, order.CreatedAt);
        Assert.Equal(81.00m, order.Total);
        Assert.Collection(
            order.Items,
            item => Assert.Equal((_catalog.A.Id, 10.00m, 3), (item.ProductId, item.UnitPrice, item.Quantity)),
            item => Assert.Equal((_catalog.B.Id, 25.50m, 2), (item.ProductId, item.UnitPrice, item.Quantity)));
    }

    [Fact]
    public void Criar_pedido_nao_altera_o_estoque()
    {
        _catalog.Place((_catalog.A, 3), (_catalog.B, 2));

        Assert.Equal(10, _catalog.A.AvailableQuantity);
        Assert.Equal(5, _catalog.B.AvailableQuantity);
    }

    [Fact]
    public void Pedido_sem_itens_e_recusado()
    {
        var refusal = Assert.Throws<InvalidOrderException>(() => _catalog.Place());

        Assert.Equal("items", refusal.Field);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Quantidade_zero_ou_negativa_e_recusada(int quantity)
    {
        // A soma das linhas de A é positiva: cada linha precisa ser conferida sozinha.
        var refusal = Assert.Throws<InvalidOrderException>(
            () => _catalog.Place((_catalog.A, 5), (_catalog.A, quantity)));

        Assert.Equal("items", refusal.Field);
    }

    [Fact]
    public void Produtos_inexistentes_sao_todos_indicados()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var refusal = Assert.Throws<ProductsNotFoundException>(() => _catalog.PlaceLines(
            Catalog.Brl, new OrderLine(first, 1), new OrderLine(_catalog.A.Id, 1), new OrderLine(second, 1)));

        Assert.Equal([first, second], refusal.ProductIds);
    }

    [Fact]
    public void Aceita_exatamente_o_disponivel_e_recusa_uma_unidade_a_mais()
    {
        var order = _catalog.Place((_catalog.B, 5));
        var refusal = Assert.Throws<InsufficientStockException>(() => _catalog.Place((_catalog.B, 6)));

        Assert.Equal(5, Assert.Single(order.Items).Quantity);
        Assert.Equal([_catalog.B.Id], refusal.ProductIds);
    }

    [Fact]
    public void Produto_sem_estoque_e_recusado()
    {
        var refusal = Assert.Throws<InsufficientStockException>(() => _catalog.Place((_catalog.D, 1)));

        Assert.Equal([_catalog.D.Id], refusal.ProductIds);
    }

    [Fact]
    public void Linhas_repetidas_que_somadas_passam_do_estoque_sao_recusadas()
    {
        var refusal = Assert.Throws<InsufficientStockException>(
            () => _catalog.Place((_catalog.A, 6), (_catalog.A, 6)));

        Assert.Equal([_catalog.A.Id], refusal.ProductIds);
    }

    [Fact]
    public void Linhas_repetidas_viram_um_item_com_a_soma()
    {
        var order = _catalog.Place((_catalog.A, 2), (_catalog.A, 3));

        Assert.Equal(5, Assert.Single(order.Items).Quantity);
        Assert.Equal(50.00m, order.Total);
    }

    [Fact]
    public void Moeda_diferente_da_do_produto_e_recusada()
    {
        var refusal = Assert.Throws<CurrencyMismatchException>(
            () => _catalog.Place(Catalog.Usd, (_catalog.A, 1), (_catalog.B, 1)));

        Assert.Equal([_catalog.A.Id, _catalog.B.Id], refusal.ProductIds);
        Assert.StartsWith("O pedido está em USD, mas há produto com preço em BRL: ", refusal.Message);
    }

    [Fact]
    public void Soma_de_quantidades_acima_do_limite_e_recusada()
    {
        var refusal = Assert.Throws<InvalidOrderException>(
            () => _catalog.Place((_catalog.A, int.MaxValue), (_catalog.A, 1)));

        Assert.Equal("items", refusal.Field);
    }

    [Fact]
    public void Data_de_criacao_e_cortada_em_microssegundos()
    {
        var exact = Catalog.Now.AddMicroseconds(123_456);

        var order = Order.Place(
            Guid.NewGuid(), Guid.NewGuid(), Catalog.Brl, [new OrderLine(_catalog.A.Id, 1)], _catalog.All, exact.AddTicks(9));

        Assert.Equal(exact, order.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, order.CreatedAt.Kind);
    }
}
