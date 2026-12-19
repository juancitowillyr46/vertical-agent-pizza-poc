using System.Net;
using System.Text.Json;

namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class MenuTests(ApiFixture api)
{
    [Fact]
    public async Task Lists_the_options_with_price_and_availability()
    {
        JsonElement[] items = await MenuAsync("pizza");

        JsonElement pepperoni = items.Single(i => i.Text("name") == "Pepperoni Pizza");
        Assert.Equal("item", pepperoni.Text("kind"));
        Assert.False(pepperoni.TryGetProperty("includes", out _));
        Assert.Equal(
            [("Medium", 28000, true), ("Large", 38000, true)],
            pepperoni.GetProperty("options").EnumerateArray().Select(o => (o.Text("label"), o.Number("price"), o.GetProperty("available").GetBoolean())));
        Assert.All(items, i => Assert.Equal("pizza", i.Text("category")));
    }

    [Fact]
    public async Task Only_combos_list_their_components()
    {
        JsonElement combo = (await MenuAsync("combo")).Single(i => i.Text("name") == "Pepperoni Combo");

        Assert.Equal("combo", combo.Text("kind"));
        Assert.Equal(
            [("Cola - 400 ml", 1), ("Pepperoni Pizza - Large", 1)],
            combo.GetProperty("includes").EnumerateArray().Select(c => (c.Text("name"), c.Number("quantity"))));
    }

    [Fact]
    public async Task An_unknown_category_is_an_empty_menu() => Assert.Empty(await MenuAsync("sushi"));

    [Theory]
    [InlineData(SeedData.PepperoniLarge, true)]
    [InlineData(SeedData.PepperoniCombo, true)]
    [InlineData(SeedData.SoldOut, false)]
    public async Task Tells_whether_an_option_is_available(string optionId, bool available)
    {
        JsonElement body = await GetAsync($"/menu/options/{optionId}/availability?quantity=2").ShouldBeAsync(HttpStatusCode.OK);

        Assert.Equal(available, body.GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task A_combo_with_a_sold_out_component_is_not_available()
    {
        const string ComboOption = "b0000000-0000-0000-0000-000000000002";
        await api.ExecuteAsync($"""
            insert into products (id, name, category, kind) values ('b0000000-0000-0000-0000-000000000001', 'Broken Combo', 'test', 'combo');
            insert into product_options (id, product_id, label, price) values ('{ComboOption}', 'b0000000-0000-0000-0000-000000000001', 'Standard', 1000);
            insert into combo_items (combo_product_id, option_id, quantity) values
              ('b0000000-0000-0000-0000-000000000001', '{SeedData.Cola400}', 1),
              ('b0000000-0000-0000-0000-000000000001', '{SeedData.SoldOut}', 1);
            """);

        JsonElement body = await GetAsync($"/menu/options/{ComboOption}/availability").ShouldBeAsync(HttpStatusCode.OK);

        Assert.False(body.GetProperty("available").GetBoolean());
        Assert.False(Assert.Single(await MenuAsync("test")).GetProperty("options")[0].GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task An_unknown_option_is_a_business_error() =>
        await GetAsync($"/menu/options/{SeedData.Unknown}/availability").ShouldFailAsync(HttpStatusCode.UnprocessableEntity, "product_not_found");

    [Theory]
    [InlineData($"/menu/options/{SeedData.Cola400}/availability?quantity=0")]
    [InlineData($"/menu/options/{SeedData.Cola400}/availability?quantity=many")]
    [InlineData("/menu/options/not-an-id/availability")]
    public async Task Invalid_parameters_are_rejected(string path) =>
        await GetAsync(path).ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters");

    private async Task<JsonElement[]> MenuAsync(string category) =>
        [.. (await GetAsync($"/menu?category={category}").ShouldBeAsync(HttpStatusCode.OK)).GetProperty("items").EnumerateArray()];

    private Task<HttpResponseMessage> GetAsync(string path) => api.Client.GetAsync(new Uri(path, UriKind.Relative));
}
