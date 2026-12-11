namespace OrderService.Domain.Orders;

/// <summary>Linha enviada por quem cria o pedido. O mesmo produto pode vir em mais de uma.</summary>
public readonly record struct OrderLine(Guid ProductId, int Quantity);
