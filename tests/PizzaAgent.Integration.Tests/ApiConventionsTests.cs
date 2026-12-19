using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class ApiConventionsTests(ApiFixture api)
{
    [Fact]
    public async Task An_unknown_route_answers_problem_details_with_code()
    {
        using HttpResponseMessage response = await api.Client.GetAsync(new Uri("/unknown", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("resource_not_found", problem.GetProperty("code").GetString());
        Assert.Equal("https://httpstatuses.com/404", problem.GetProperty("type").GetString());
        Assert.Equal("/unknown", problem.GetProperty("instance").GetString());
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task The_documentation_is_served_in_development(string path)
    {
        using HttpResponseMessage response = await api.Client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
