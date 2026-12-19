using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Features.Orders.CancelOrder;

public sealed record CancelOrderResponse(Guid Id, OrderStatus Status);
