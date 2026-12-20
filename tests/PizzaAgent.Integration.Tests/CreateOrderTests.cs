using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class CreateOrderTests(ApiFixture api)
{
    [Fact]
    public async Task Creates_a_confirmed_order_with_its_total()
    {
        JsonObject request = OrderRequests.Valid();
        request["items"] = new JsonArray(OrderRequests.Item(SeedData.PepperoniLarge, notes: "no onions"), OrderRequests.Item(SeedData.Cola400));

        using HttpResponseMessage response = await api.CreateOrderAsync(request);
        JsonElement order = await Task.FromResult(response).ShouldBeAsync(HttpStatusCode.Created);

        string id = order.Text("id")!;
        Assert.Equal($"/orders/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("confirmed", order.Text("status"));
        Assert.Equal((43000, 4000, 47000), (order.Number("subtotal"), order.Number("deliveryFee"), order.Number("total")));
        Assert.Equal(("Centro", 0.7m), (order.GetProperty("restaurant").Text("name"), order.GetProperty("restaurant").GetProperty("distanceKm").GetDecimal()));
        JsonElement line = order.GetProperty("lines")[0];
        Assert.Equal(("Pepperoni Pizza - Large", 38000, "no onions"), (line.Text("name"), line.Number("unitPrice"), line.Text("notes")));
        Assert.EndsWith("Z", order.Text("createdAt"), StringComparison.Ordinal);
        Assert.Equal("Carlos|+573001234567|47000|confirmed", await api.ScalarAsync<string>(
            $"select concat_ws('|', customer_name, customer_phone, total, status) from orders where id = '{id}'"));
        Assert.Equal("confirmed", await api.ScalarAsync<string>($"select string_agg(status, ',') from order_status_history where order_id = '{id}'"));
    }

    [Fact]
    public async Task Assigns_the_only_restaurant_that_covers_the_location()
    {
        JsonObject request = OrderRequests.Valid();
        request["location"] = JsonSerializer.SerializeToNode(SeedData.Manizales);

        JsonElement order = await api.CreateOrderAsync(request).ShouldBeAsync(HttpStatusCode.Created);

        Assert.Equal(("Santa Rosa de Cabal", 15000), (order.GetProperty("restaurant").Text("name"), order.Number("deliveryFee")));
    }

    [Fact]
    public async Task Past_orders_keep_the_name_and_price_they_were_sold_with()
    {
        const string Option = "b0000000-0000-0000-0000-000000000012";
        await api.ExecuteAsync($"""
            insert into products (id, name, category) values ('b0000000-0000-0000-0000-000000000011', 'Old Name', 'snapshot');
            insert into product_options (id, product_id, label, price) values ('{Option}', 'b0000000-0000-0000-0000-000000000011', 'Old Label', 1000);
            """);
        JsonObject request = OrderRequests.Valid();
        request["items"] = new JsonArray(OrderRequests.Item(Option));
        string id = (await api.CreateOrderAsync(request).ShouldBeAsync(HttpStatusCode.Created)).Text("id")!;

        await api.ExecuteAsync($"""
            update products set name = 'New Name' where id = 'b0000000-0000-0000-0000-000000000011';
            update product_options set label = 'New Label', price = 9999 where id = '{Option}';
            """);

        Assert.Equal("Old Name|Old Label|1000", await api.ScalarAsync<string>(
            $"select concat_ws('|', product_name, option_label, unit_price) from order_items where order_id = '{id}'"));
    }

    [Fact]
    public async Task A_combo_is_one_line_that_keeps_its_contents()
    {
        JsonObject request = OrderRequests.Valid();
        request["items"] = new JsonArray(OrderRequests.Item(SeedData.PepperoniCombo));

        JsonElement order = await api.CreateOrderAsync(request).ShouldBeAsync(HttpStatusCode.Created);

        Assert.Equal(40000, order.Number("subtotal"));
        Assert.True(await api.ScalarAsync<bool>($$"""
            select contents = '[{"name":"Cola - 400 ml","quantity":1},{"name":"Pepperoni Pizza - Large","quantity":1}]'::jsonb
            from order_items where order_id = '{{order.Text("id")}}'
            """));
    }

    [Theory]
    [InlineData("confirmed", "false", "confirmation_required")]
    [InlineData("confirmed", null, "confirmation_required")]
    [InlineData("location", """{"latitude":4.711,"longitude":-74.072}""", "delivery_zone_not_covered")]
    [InlineData("items", $$"""[{"optionId":"{{SeedData.Unknown}}","quantity":1}]""", "product_not_found")]
    [InlineData("items", $$"""[{"optionId":"{{SeedData.Cola400}}","quantity":1},{"optionId":"{{SeedData.SoldOut}}","quantity":1}]""", "option_unavailable")]
    public async Task A_broken_rule_saves_nothing(string field, string? json, string code)
    {
        long before = await CountOrdersAsync();
        JsonObject request = With(field, json);

        await api.CreateOrderAsync(request).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, code);

        Assert.Equal(before, await CountOrdersAsync());
    }

    [Theory]
    [InlineData("items", "[]", "items")]
    [InlineData("customer", null, "customer")]
    [InlineData("customer", """{"name":" ","phone":"+573001234567"}""", "customer.name")]
    [InlineData("customer", """{"name":"Carlos","phone":"call me"}""", "customer.phone")]
    [InlineData("address", "\"\"", "address")]
    [InlineData("address", "\"a\\u0000b\"", "address")]
    [InlineData("location", """{"latitude":4.81}""", "location.longitude")]
    public async Task Invalid_data_is_rejected_by_field(string field, string? json, string expectedField)
    {
        JsonElement problem = await api.CreateOrderAsync(With(field, json)).ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters");

        Assert.Equal([expectedField], problem.ErrorFields());
    }

    private static JsonObject With(string field, string? json)
    {
        JsonObject request = OrderRequests.Valid();
        request.Remove(field);
        if (json is not null)
        {
            request[field] = JsonNode.Parse(json);
        }

        return request;
    }

    private Task<long> CountOrdersAsync() => api.ScalarAsync<long>("select count(*) from orders");
}
