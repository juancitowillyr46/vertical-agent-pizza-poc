namespace PizzaAgent.Api.Features.Orders.CreateOrder;

/// <summary>The restaurant is assigned by the API. <c>Confirmed</c> must be true: the customer accepted the summary and total.</summary>
public sealed record CreateOrderRequest(
    IReadOnlyList<OrderItemRequest>? Items,
    CustomerRequest? Customer,
    string? Address,
    LocationRequest? Location,
    bool Confirmed);

public sealed record OrderItemRequest(Guid OptionId, int Quantity, string? Notes);

public sealed record CustomerRequest(string? Name, string? Phone);

public sealed record LocationRequest(double? Latitude, double? Longitude);
