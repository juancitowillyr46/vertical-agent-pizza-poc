using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Features.Orders.CreateOrder;

public sealed record CreateOrderResponse(
    Guid Id,
    OrderStatus Status,
    RestaurantResponse Restaurant,
    IReadOnlyList<OrderLineResponse> Lines,
    int Subtotal,
    int DeliveryFee,
    int Total,
    DateTime CreatedAt);

public sealed record RestaurantResponse(Guid Id, string Name, decimal DistanceKm);

public sealed record OrderLineResponse(Guid OptionId, string Name, int Quantity, int UnitPrice, string? Notes);
