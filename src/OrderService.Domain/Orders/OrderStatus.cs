namespace OrderService.Domain.Orders;

public enum OrderStatus
{
    /// <summary>Existe no enunciado e é aceito no filtro, mas nenhum pedido passa por ele.</summary>
    Draft,

    /// <summary>Pedido criado; nenhum estoque baixado.</summary>
    Placed,

    /// <summary>Estoque baixado.</summary>
    Confirmed,

    /// <summary>Encerrado; o que tinha sido baixado foi devolvido.</summary>
    Canceled,
}
