using OrderService.Api.Orders;
using OrderService.Domain.Orders;

namespace OrderService.UnitTests.Api;

public class RequestValuesTests
{
    [Theory]
    [InlineData("2026-12-09T18:00:00")]
    [InlineData("2026-12-09T18:00:00Z")]
    [InlineData("2026-12-09T18:00:00.000")]
    [InlineData("2026-12-09T15:00:00-03:00")]
    [InlineData("2026-12-09T20:30:00+02:30")]
    public void Data_sem_fuso_e_lida_como_UTC(string text)
    {
        var expected = new DateTime(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

        Assert.Equal(expected, RequestValues.ParseFrom(text));
        Assert.Equal(expected, RequestValues.ParseTo(text));
        Assert.Equal(DateTimeKind.Utc, RequestValues.ParseFrom(text)!.Value.Kind);
    }

    [Fact]
    public void Fracao_de_segundo_e_preservada()
    {
        Assert.Equal(
            new DateTime(2026, 12, 9, 18, 20, 31, DateTimeKind.Utc).AddMicroseconds(123_456),
            RequestValues.ParseFrom("2026-12-09T18:20:31.123456Z"));
    }

    [Fact]
    public void Data_inicial_sem_hora_vale_desde_o_comeco_do_dia()
    {
        Assert.Equal(new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc), RequestValues.ParseFrom("2026-12-09"));
    }

    [Theory]
    [InlineData("2026-12-09", 2026, 12, 9)]
    [InlineData("9999-12-31", 9999, 12, 31)]
    public void Data_final_sem_hora_vale_ate_o_fim_do_dia(string text, int year, int month, int day)
    {
        Assert.Equal(
            new DateTime(year, month, day, 23, 59, 59, DateTimeKind.Utc).AddMicroseconds(999_999),
            RequestValues.ParseTo(text));
    }

    [Fact]
    public void Fuso_com_mais_nao_codificado_e_recusado()
    {
        // O "+" vira espaço quando a URL é lida.
        const string text = "2026-12-09T18:00:00 03:00";

        Assert.Null(RequestValues.ParseFrom(text));
        Assert.Null(RequestValues.ParseTo(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ontem")]
    [InlineData("09/12/2026")]
    [InlineData("2026-02-30")]
    [InlineData("2026-12-09 18:00:00")]
    [InlineData("0001-01-01T00:00:00+14:00")]
    [InlineData("9999-12-31T23:59:59-14:00")]
    public void Data_ilegivel_e_recusada(string? text)
    {
        Assert.Null(RequestValues.ParseFrom(text));
        Assert.Null(RequestValues.ParseTo(text));
    }

    [Theory]
    [InlineData("Placed")]
    [InlineData("placed")]
    [InlineData("PLACED")]
    public void Situacao_nao_diferencia_maiusculas(string text)
    {
        Assert.Equal(OrderStatus.Placed, RequestValues.ParseStatus(text));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("Placed,Confirmed")]
    [InlineData("Pago")]
    public void Situacao_numerica_e_recusada(string text)
    {
        Assert.Null(RequestValues.ParseStatus(text));
    }

    [Theory]
    [InlineData("0a000000-0000-4000-8000-000000000001", true)]
    [InlineData("0a00000000004000800000000000001", false)]
    [InlineData("{0a000000-0000-4000-8000-000000000001}", false)]
    [InlineData("123", false)]
    public void Identificador_so_e_aceito_como_UUID_com_hifens(string text, bool accepted)
    {
        Assert.Equal(accepted, RequestValues.ParseId(text) is not null);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1.0")]
    [InlineData("1 ")]
    [InlineData("2147483648")]
    public void Numero_fora_do_formato_ou_do_limite_e_recusado(string text)
    {
        Assert.Null(RequestValues.ParseNumber(text));
    }
}
