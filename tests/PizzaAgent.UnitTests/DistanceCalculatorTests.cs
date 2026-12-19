using PizzaAgent.Api.Infrastructure.Geo;

namespace PizzaAgent.UnitTests;

public sealed class DistanceCalculatorTests
{
    [Fact]
    public void The_distance_to_the_same_point_is_zero() =>
        Assert.Equal(0, DistanceCalculator.KilometersBetween(4.8143, -75.6946, 4.8143, -75.6946));

    [Theory]
    [InlineData(0, 0, 0, 1, 111.195)] // one degree of the equator
    [InlineData(0, 0, 90, 0, 10007.557)] // equator to pole
    [InlineData(0, 0, 0, 180, 20015.115)] // antipodes
    [InlineData(0, 179.5, 0, -179.5, 111.195)] // across the antimeridian
    public void Matches_known_distances(double latitude1, double longitude1, double latitude2, double longitude2, double expectedKm) =>
        Assert.Equal(expectedKm, DistanceCalculator.KilometersBetween(latitude1, longitude1, latitude2, longitude2), tolerance: 0.01);

    [Fact]
    public void The_distance_is_the_same_in_both_directions() =>
        Assert.Equal(
            DistanceCalculator.KilometersBetween(4.8143, -75.6946, 4.711, -74.072),
            DistanceCalculator.KilometersBetween(4.711, -74.072, 4.8143, -75.6946),
            precision: 9);

    [Theory]
    [InlineData(4.999, true)]
    [InlineData(5.0, true)]
    [InlineData(5.001, false)]
    public void The_edge_of_the_radius_is_covered(double distanceKm, bool covered) =>
        Assert.Equal(covered, DeliveryCoverage.IsWithinRadius(distanceKm, 5.00m));
}
