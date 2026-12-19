namespace PizzaAgent.Api.Features.Coverage.CheckDeliveryCoverage;

public sealed record CheckDeliveryCoverageRequest(CoverageLocationRequest? Location);

public sealed record CoverageLocationRequest(double? Latitude, double? Longitude);
