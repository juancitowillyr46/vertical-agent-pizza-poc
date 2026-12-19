using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Features.Orders.UpdateOrderStatus;

public sealed record UpdateOrderStatusResponse(Guid Id, OrderStatus Status);
