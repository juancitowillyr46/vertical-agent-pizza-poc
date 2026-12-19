using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class CalculateTotalTests(ApiFixture api)
{
    [Fact]
    public async Task Adds_the_delivery_fee_of_the_restaurant()
    {
        JsonElement quote = await QuoteAsync(new
        {
            items = new object[] { new { optionId = SeedData.PepperoniLarge, quantity = 2, notes = "no onions" }, new { optionId = SeedData.PepperoniCombo, quantity = 1 } },
            restaurantId = SeedData.Centro,
        }).ShouldBeAsync(HttpStatusCode.OK);

        Assert.Equal((116000, 4000, 120000), (quote.Number("subtotal"), quote.Number("deliveryFee"), quote.Number("total")));
        JsonElement line = quote.GetProperty("lines")[0];
        Assert.Equal(("Pepperoni Pizza - Large", 2, 38000, "no onions"), (line.Text("name"), line.Number("quantity"), line.Number("unitPrice"), line.Text("notes")));
    }

    [Fact]
    public async Task Without_a_restaurant_the_delivery_fee_is_unknown()
    {
        JsonElement quote = await QuoteAsync(OneItem(SeedData.Cola400)).ShouldBeAsync(HttpStatusCode.OK);

        Assert.Equal(JsonValueKind.Null, quote.GetProperty("deliveryFee").ValueKind);
        Assert.Equal((5000, 5000), (quote.Number("subtotal"), quote.Number("total")));
    }

    [Theory]
    [InlineData(SeedData.Unknown, null, "product_not_found")]
    [InlineData(SeedData.SoldOut, null, "option_unavailable")]
    [InlineData(SeedData.Cola400, SeedData.Unknown, "restaurant_not_found")]
    public async Task Broken_rules_are_business_errors(string optionId, string? restaurantId, string code) =>
        await QuoteAsync(OneItem(optionId, restaurantId: restaurantId)).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, code);

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task The_quantity_has_limits(int quantity)
    {
        JsonElement problem = await QuoteAsync(OneItem(SeedData.Cola400, quantity)).ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters");

        Assert.Equal(["items[0].quantity"], problem.ErrorFields());
    }

    [Theory]
    [InlineData("""{"items":[]}""")]
    [InlineData("""{}""")]
    [InlineData("""{"items":[null]}""")]
    public async Task Missing_items_are_rejected(string json) =>
        await QuoteAsync(JsonSerializer.Deserialize<JsonElement>(json)).ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters");

    private static object OneItem(string optionId, int quantity = 1, string? restaurantId = null) =>
        new { items = new[] { new { optionId, quantity } }, restaurantId };

    private Task<HttpResponseMessage> QuoteAsync(object body) => api.Client.PostAsJsonAsync("/orders/quotes", body);
}
