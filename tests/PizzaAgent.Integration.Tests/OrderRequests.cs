using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PizzaAgent.Integration.Tests;

internal static class OrderRequests
{
    /// <summary>A valid order of one Cola, delivered in Pereira.</summary>
    public static JsonObject Valid() =>
        new()
        {
            ["items"] = new JsonArray(Item(SeedData.Cola400)),
            ["customer"] = new JsonObject { ["name"] = "Carlos", ["phone"] = "+573001234567" },
            ["address"] = "Calle 10 # 5-20, Pereira",
            ["location"] = JsonSerializer.SerializeToNode(SeedData.Pereira),
            ["confirmed"] = true,
        };

    public static JsonObject Item(string optionId, int quantity = 1, string? notes = null) =>
        new() { ["optionId"] = optionId, ["quantity"] = quantity, ["notes"] = notes };

    public static Task<HttpResponseMessage> CreateOrderAsync(this ApiFixture api, JsonObject body) => api.Client.PostAsJsonAsync("/orders", body);

    public static async Task<string> CreateValidOrderAsync(this ApiFixture api) =>
        (await api.CreateOrderAsync(Valid()).ShouldBeAsync(HttpStatusCode.Created)).Text("id")!;
}
