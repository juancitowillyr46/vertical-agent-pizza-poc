using System.Net.Http.Json;
using System.Text.Json;

namespace PizzaAgent.ConsoleClient;

internal sealed record ChatLocation(double Latitude, double Longitude);

internal sealed record ChatReply(Guid ConversationId, string Reply, Guid? OrderId);

internal sealed record OrderState(Guid Id, string Status);

internal sealed record ApiProblem(string? Code, string? Detail);

internal sealed class ChatApiException(string message) : Exception(message);

internal sealed class ChatApi(HttpClient http)
{
    public async Task<ChatReply> SendAsync(Guid? conversationId, string message, ChatLocation? location)
    {
        using HttpResponseMessage response = await http.PostAsJsonAsync("chat", new { conversationId, message, location });
        if (!response.IsSuccessStatusCode)
        {
            throw new ChatApiException(await DescribeAsync(response));
        }

        return (await response.Content.ReadFromJsonAsync<ChatReply>())!;
    }

    public async Task<string> StatusAsync(Guid orderId, CancellationToken ct) =>
        (await http.GetFromJsonAsync<OrderState>($"orders/{orderId}", ct))!.Status;

    private static async Task<string> DescribeAsync(HttpResponseMessage response)
    {
        try
        {
            ApiProblem? problem = await response.Content.ReadFromJsonAsync<ApiProblem>();
            return $"{problem?.Code}: {problem?.Detail}";
        }
        catch (JsonException)
        {
            return $"La API respondió {(int)response.StatusCode}.";
        }
    }
}
