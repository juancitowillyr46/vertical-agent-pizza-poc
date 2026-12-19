namespace PizzaAgent.Api.Infrastructure.Geo;

/// <summary>Great-circle distance between two coordinates (Haversine).</summary>
public static class DistanceCalculator
{
    private const double EarthRadiusKm = 6371.0088;

    public static double KilometersBetween(double latitude1, double longitude1, double latitude2, double longitude2)
    {
        double halfLatitude = double.DegreesToRadians(latitude2 - latitude1) / 2;
        double halfLongitude = double.DegreesToRadians(longitude2 - longitude1) / 2;
        double haversine =
            (Math.Sin(halfLatitude) * Math.Sin(halfLatitude))
            + (Math.Cos(double.DegreesToRadians(latitude1)) * Math.Cos(double.DegreesToRadians(latitude2))
                * Math.Sin(halfLongitude) * Math.Sin(halfLongitude));
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(haversine)));
    }
}
