using OrderService.Domain;
using OrderService.Domain.Products;

namespace OrderService.UnitTests.Domain;

public class ProductTests
{
    private readonly Product _product = new(Guid.NewGuid(), 10.00m, Catalog.Brl, 10);

    [Fact]
    public void Baixa_reduz_o_disponivel()
    {
        _product.Withdraw(3);

        Assert.Equal(7, _product.AvailableQuantity);
    }

    [Fact]
    public void Baixa_acima_do_disponivel_e_recusada_sem_alterar_a_quantidade()
    {
        var refusal = Assert.Throws<InsufficientStockException>(() => _product.Withdraw(11));

        Assert.Equal([_product.Id], refusal.ProductIds);
        Assert.Equal(10, _product.AvailableQuantity);
    }

    [Fact]
    public void Devolucao_aumenta_o_disponivel()
    {
        _product.Return(3);

        Assert.Equal(13, _product.AvailableQuantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Movimento_sem_quantidade_positiva_e_recusado(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _product.Withdraw(quantity));
        Assert.Throws<ArgumentOutOfRangeException>(() => _product.Return(quantity));
        Assert.Equal(10, _product.AvailableQuantity);
    }
}
