namespace PizzaAgent.Api.Features.Orders.CalculateTotal;

/// <summary>Without <c>RestaurantId</c> the delivery fee is still unknown and the total does not include it.</summary>
public sealed record CalculateTotalRequest(IReadOnlyList<QuoteItemRequest>? Items, Guid? RestaurantId);

public sealed record QuoteItemRequest(Guid OptionId, int Quantity, string? Notes);
