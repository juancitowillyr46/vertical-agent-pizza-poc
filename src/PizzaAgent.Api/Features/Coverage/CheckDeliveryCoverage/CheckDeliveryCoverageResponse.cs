namespace PizzaAgent.Api.Features.Coverage.CheckDeliveryCoverage;

/// <summary>Restaurants that deliver to the location, nearest first.</summary>
public sealed record CheckDeliveryCoverageResponse(bool Covered, IReadOnlyList<CoveringRestaurantResponse> Restaurants);

public sealed record CoveringRestaurantResponse(Guid Id, string Name, decimal DistanceKm, int DeliveryFee);
