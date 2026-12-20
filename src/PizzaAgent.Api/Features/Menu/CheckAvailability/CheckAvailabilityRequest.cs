namespace PizzaAgent.Api.Features.Menu.CheckAvailability;

/// <summary>Without <c>Quantity</c>, one unit is assumed.</summary>
public sealed record CheckAvailabilityRequest(Guid OptionId, int? Quantity);
