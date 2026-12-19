using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class CheckDeliveryCoverageTests(ApiFixture api)
{
    [Fact]
    public async Task Lists_every_restaurant_that_covers_the_location_nearest_first()
    {
        JsonElement body = await CheckAsync(new { location = SeedData.Pereira }).ShouldBeAsync(HttpStatusCode.OK);

        Assert.True(body.GetProperty("covered").GetBoolean());
        JsonElement[] restaurants = [.. body.GetProperty("restaurants").EnumerateArray()];
        Assert.Equal(["Centro", "Dosquebradas", "Santa Rosa de Cabal"], restaurants.Select(r => r.Text("name")));
        Assert.Equal(4000, restaurants[0].Number("deliveryFee"));
        Assert.Equal(0.7m, restaurants[0].GetProperty("distanceKm").GetDecimal());
    }

    [Fact]
    public async Task Finds_the_only_restaurant_that_covers_the_location()
    {
        JsonElement body = await CheckAsync(new { location = SeedData.Manizales }).ShouldBeAsync(HttpStatusCode.OK);

        Assert.Equal("Santa Rosa de Cabal", Assert.Single(body.GetProperty("restaurants").EnumerateArray()).Text("name"));
    }

    [Fact]
    public async Task A_location_out_of_every_radius_is_a_business_error() =>
        await CheckAsync(new { location = SeedData.Bogota }).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, "delivery_zone_not_covered");

    [Theory]
    [InlineData("""{}""", "location")]
    [InlineData("""{"location":{"longitude":-75.69}}""", "location.latitude")]
    [InlineData("""{"location":{"latitude":91,"longitude":-75.69}}""", "location.latitude")]
    [InlineData("""{"location":{"latitude":4.81,"longitude":-181}}""", "location.longitude")]
    public async Task An_invalid_location_is_rejected(string json, string field)
    {
        JsonElement problem = await CheckAsync(JsonSerializer.Deserialize<JsonElement>(json)).ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters");

        Assert.Equal([field], problem.ErrorFields());
    }

    [Fact]
    public async Task A_malformed_value_names_its_path()
    {
        JsonElement problem = await CheckAsync(new { location = new { latitude = "north", longitude = 1 } }).ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters");

        Assert.Contains("$.location.latitude", problem.Text("detail"), StringComparison.Ordinal);
    }

    private Task<HttpResponseMessage> CheckAsync(object body) => api.Client.PostAsJsonAsync("/coverage/checks", body);
}
