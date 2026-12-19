using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Infrastructure.Geo;

public sealed record CoveringRestaurant(Guid Id, string Name, int DeliveryFee, double DistanceKm)
{
    /// <summary>Distance as stored and shown, with two decimals.</summary>
    public decimal RoundedDistanceKm => Math.Round((decimal)DistanceKm, 2);
}

internal static class DeliveryCoverage
{
    /// <summary>Active restaurants that deliver to the location, nearest first.</summary>
    public static async Task<IReadOnlyList<CoveringRestaurant>> FindCoveringAsync(this AppDbContext db, double latitude, double longitude, CancellationToken ct)
    {
        List<Restaurant> restaurants = await db.Restaurants.AsNoTracking().Where(r => r.IsActive).ToListAsync(ct);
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

    /// <summary>The edge of the radius is covered.</summary>
    internal static bool IsWithinRadius(double distanceKm, decimal radiusKm) => distanceKm <= (double)radiusKm;
}
