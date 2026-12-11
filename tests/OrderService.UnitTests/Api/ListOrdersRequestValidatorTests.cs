using OrderService.Api.Orders;
using OrderService.Api.Validation;

namespace OrderService.UnitTests.Api;

public class ListOrdersRequestValidatorTests
{
    private static readonly ListOrdersRequest Empty = new(null, null, null, null, null, null);

    private readonly ListOrdersRequestValidator _validator = new();

    [Fact]
    public void Sem_parametros_usa_a_primeira_pagina_com_vinte()
    {
        Assert.Empty(InvalidFields(Empty));

        var filter = Empty.ToFilter();
        Assert.Equal((1, 20), (filter.Page, filter.PageSize));
    }

    [Theory]
    [InlineData("21474837", "100", true)] // deslocamento de 2.147.483.600
    [InlineData("21474838", "100", false)] // deslocamento de 2.147.483.700, acima do int
    [InlineData("2147483647", "1", true)]
    [InlineData("2147483647", null, false)]
    public void Pagina_com_deslocamento_acima_do_limite_e_recusada(string page, string? pageSize, bool accepted)
    {
        var fields = InvalidFields(Empty with { Page = page, PageSize = pageSize });

        Assert.Equal(accepted ? [] : ["Page"], fields);
    }

    [Fact]
    public void Inicio_depois_do_fim_e_recusado()
    {
        Assert.Equal(["From"], InvalidFields(Empty with { From = "2026-12-10", To = "2026-12-09" }));
        Assert.Empty(InvalidFields(Empty with { From = "2026-12-09", To = "2026-12-09" }));
    }

    [Fact]
    public void Todos_os_parametros_com_problema_sao_informados_de_uma_vez()
    {
        var request = new ListOrdersRequest("123", "Pago", "ontem", "hoje", "0", "101");

        Assert.Equal(["CustomerId", "Status", "From", "To", "Page", "PageSize"], InvalidFields(request));
    }

    private IEnumerable<string> InvalidFields(ListOrdersRequest request) =>
        _validator.Validate(request).Errors.Select(error => error.PropertyName);
}
