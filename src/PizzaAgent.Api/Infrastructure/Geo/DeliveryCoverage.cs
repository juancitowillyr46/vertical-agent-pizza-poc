using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Infrastructure.Geo;

public sealed record CoveringRestaurant(Guid Id, string Name, int DeliveryFee, double DistanceKm)
{
    public decimal RoundedDistanceKm => Math.Round((decimal)DistanceKm, 2);
}

internal static class DeliveryCoverage
{
    public static async Task<IReadOnlyList<CoveringRestaurant>> FindCoveringAsync(this AppDbContext db, double latitude, double longitude, CancellationToken ct)
    {
        var restaurants = await db.Restaurants
            .Where(r => r.IsActive)
            .Select(r => new { r.Id, r.Name, r.Latitude, r.Longitude, r.DeliveryRadiusKm, r.DeliveryFee })
            .ToListAsync(ct);
        return
        [
            .. restaurants
                .Select(r => (Restaurant: r, DistanceKm: DistanceCalculator.KilometersBetween(latitude, longitude, r.Latitude, r.Longitude)))
                .Where(x => IsWithinRadius(x.DistanceKm, x.Restaurant.DeliveryRadiusKm))
                .OrderBy(x => x.DistanceKm)
                .ThenBy(x => x.Restaurant.Name, StringComparer.Ordinal)
                .Select(x => new CoveringRestaurant(x.Restaurant.Id, x.Restaurant.Name, x.Restaurant.DeliveryFee, x.DistanceKm)),
        ];
    }

    internal static bool IsWithinRadius(double distanceKm, decimal radiusKm) => distanceKm <= (double)radiusKm;
}
