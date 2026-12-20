using Microsoft.Extensions.AI;

namespace PizzaAgent.Integration.Tests;

/// <summary>Model that answers with the script of each test, so the tests need no Ollama.</summary>
public sealed class ScriptedChatClient : IChatClient
{
    private readonly Queue<Func<CancellationToken, Task<ChatMessage>>> _script = new();

    /// <summary>Messages of every call since the last <see cref="Reset"/>.</summary>
    public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

    public void Reset()
    {
        _script.Clear();
        Requests.Clear();
    }

    public ScriptedChatClient Says(string text) => Does(_ => Task.FromResult(new ChatMessage(ChatRole.Assistant, text)));

    public ScriptedChatClient Calls(params (string Name, object Arguments)[] calls) =>
        Does(_ => Task.FromResult(new ChatMessage(ChatRole.Assistant, [.. calls.Select(ToContent)])));

    public ScriptedChatClient Does(Func<CancellationToken, Task<ChatMessage>> answer)
    {
        _script.Enqueue(answer);
        return this;
    }

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Requests.Add([.. messages]);
        return new ChatResponse(await _script.Dequeue()(cancellationToken));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private static AIContent ToContent((string Name, object Arguments) call) =>
        new FunctionCallContent(
            Guid.NewGuid().ToString(),
            call.Name,
            call.Arguments.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(call.Arguments)));
}
