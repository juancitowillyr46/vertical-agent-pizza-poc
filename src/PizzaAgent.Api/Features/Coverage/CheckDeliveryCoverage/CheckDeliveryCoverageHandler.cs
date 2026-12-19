using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;
using PizzaAgent.Api.Infrastructure.Geo;

namespace PizzaAgent.Api.Features.Coverage.CheckDeliveryCoverage;

public sealed class CheckDeliveryCoverageHandler(AppDbContext db)
{
    public async Task<Result<CheckDeliveryCoverageResponse>> Handle(CheckDeliveryCoverageRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        IReadOnlyList<CoveringRestaurant> covering = await db.FindCoveringAsync(request.Location!.Latitude!.Value, request.Location.Longitude!.Value, ct);
        return covering.Count == 0
            ? CoverageErrors.ZoneNotCovered
            : new CheckDeliveryCoverageResponse(true, [.. covering.Select(r => new CoveringRestaurantResponse(r.Id, r.Name, r.RoundedDistanceKm, r.DeliveryFee))]);
    }
}
