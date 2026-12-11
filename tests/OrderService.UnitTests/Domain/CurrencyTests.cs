using OrderService.Domain;

namespace OrderService.UnitTests.Domain;

public class CurrencyTests
{
    [Theory]
    [InlineData("BRL")]
    [InlineData("brl")]
    [InlineData("bRl")]
    public void Moeda_aceita_tres_letras_e_normaliza_para_maiusculas(string code)
    {
        var currency = Currency.FromCode(code);

        Assert.Equal("BRL", currency.Code);
        Assert.Equal(Currency.FromCode("BRL"), currency);
    }

    [Theory]
    [InlineData("")]
    [InlineData("BR")]
    [InlineData("REAL")]
    [InlineData("BR1")]
    [InlineData("BR ")]
    [InlineData("ÇÃO")]
    public void Moeda_com_formato_invalido_e_recusada(string code)
    {
        Assert.False(Currency.IsValidCode(code));
        Assert.Throws<ArgumentException>(() => Currency.FromCode(code));
    }
}
