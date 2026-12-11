using OrderService.Domain;

namespace OrderService.Application.Orders;

public sealed class OrderNotFoundException() : DomainException("order_not_found", "Pedido não encontrado.");
