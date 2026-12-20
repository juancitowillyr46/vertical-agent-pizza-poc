using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class OrderStatusTests(ApiFixture api)
{
    [Fact]
    public async Task An_order_advances_until_it_is_delivered()
    {
        string id = await api.CreateValidOrderAsync();

        foreach (string status in (string[])["preparing", "on_the_way", "delivered"])
        {
            Assert.Equal(status, (await MoveAsync(id, status).ShouldBeAsync(HttpStatusCode.OK)).Text("status"));
            Assert.Equal(status, (await GetAsync(id).ShouldBeAsync(HttpStatusCode.OK)).Text("status"));
        }

        Assert.Equal("confirmed,preparing,on_the_way,delivered", await HistoryAsync(id));
    }

    [Fact]
    public async Task A_transition_out_of_order_is_a_conflict_and_changes_nothing()
    {
        string id = await api.CreateValidOrderAsync();

        JsonElement problem = await MoveAsync(id, "delivered").ShouldFailAsync(HttpStatusCode.Conflict, "invalid_status_transition");

        Assert.Contains("preparing, cancelled", problem.Text("detail"), StringComparison.Ordinal);
        Assert.Equal("confirmed", await HistoryAsync(id));
    }

    [Theory]
    [InlineData()]
    [InlineData("preparing")]
    public async Task An_order_can_be_cancelled_until_it_is_on_the_way(params string[] previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        string id = await api.CreateValidOrderAsync();
        foreach (string status in previous)
        {
            await MoveAsync(id, status).ShouldBeAsync(HttpStatusCode.OK);
        }

        Assert.Equal("cancelled", (await CancelAsync(id).ShouldBeAsync(HttpStatusCode.OK)).Text("status"));

        await CancelAsync(id).ShouldFailAsync(HttpStatusCode.Conflict, "order_not_modifiable");
        Assert.Equal(string.Join(',', ["confirmed", .. previous, "cancelled"]), await HistoryAsync(id));
    }

    [Fact]
    public async Task An_order_on_the_way_cannot_be_cancelled()
    {
        string id = await api.CreateValidOrderAsync();
        await MoveAsync(id, "preparing").ShouldBeAsync(HttpStatusCode.OK);
        await MoveAsync(id, "on_the_way").ShouldBeAsync(HttpStatusCode.OK);

        await CancelAsync(id).ShouldFailAsync(HttpStatusCode.Conflict, "order_not_modifiable");
    }

    [Fact]
    public async Task Simultaneous_changes_record_the_status_once()
    {
        string id = await api.CreateValidOrderAsync();

        HttpResponseMessage[] responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => MoveAsync(id, "preparing")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal("confirmed,preparing", await HistoryAsync(id));
    }

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        await GetAsync(SeedData.Unknown).ShouldFailAsync(HttpStatusCode.NotFound, "order_not_found");
        await CancelAsync(SeedData.Unknown).ShouldFailAsync(HttpStatusCode.NotFound, "order_not_found");
        await MoveAsync(SeedData.Unknown, "preparing").ShouldFailAsync(HttpStatusCode.NotFound, "order_not_found");
    }

    [Theory]
    [InlineData("""{"status":"cooking"}""")]
    [InlineData("""{"status":2}""")]
    [InlineData("""{}""")]
    public async Task An_unknown_status_is_rejected(string json) =>
        await api.Client.PatchAsJsonAsync($"/orders/{SeedData.Unknown}/status", JsonSerializer.Deserialize<JsonElement>(json))
            .ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters");

    private Task<HttpResponseMessage> GetAsync(string id) => api.Client.GetAsync(new Uri($"/orders/{id}", UriKind.Relative));

    private Task<HttpResponseMessage> CancelAsync(string id) => api.Client.PostAsync(new Uri($"/orders/{id}/cancellation", UriKind.Relative), content: null);

    private Task<HttpResponseMessage> MoveAsync(string id, string status) => api.Client.PatchAsJsonAsync($"/orders/{id}/status", new { status });

    private Task<string?> HistoryAsync(string id) =>
        api.ScalarAsync<string>($"select string_agg(status, ',' order by changed_at) from order_status_history where order_id = '{id}'");
}
