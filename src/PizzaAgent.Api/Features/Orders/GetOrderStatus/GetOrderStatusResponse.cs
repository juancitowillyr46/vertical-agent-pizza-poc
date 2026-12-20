using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Features.Orders.GetOrderStatus;

public sealed record GetOrderStatusResponse(Guid Id, OrderStatus Status);
