using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PizzaAgent.Integration.Tests;

internal static class HttpAssertions
{
    public static async Task<JsonElement> ShouldBeAsync(this Task<HttpResponseMessage> pending, HttpStatusCode status)
    {
        using HttpResponseMessage response = await pending;
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"Expected {status} but got {response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    public static async Task<JsonElement> ShouldFailAsync(this Task<HttpResponseMessage> pending, HttpStatusCode status, string code)
    {
        using HttpResponseMessage response = await pending;
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((status, code), (response.StatusCode, problem.Text("code")));
        Assert.Equal((int)status, problem.Number("status"));
        return problem;
    }

    public static IEnumerable<string> ErrorFields(this JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name);

    public static string? Text(this JsonElement element, string property) => element.GetProperty(property).GetString();

    public static int Number(this JsonElement element, string property) => element.GetProperty(property).GetInt32();
}
