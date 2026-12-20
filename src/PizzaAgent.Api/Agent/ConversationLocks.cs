using System.Collections.Concurrent;

namespace PizzaAgent.Api.Agent;

/// <summary>One message at a time per conversation. In memory: enough for a single instance of the API.</summary>
public sealed class ConversationLocks
{
    private readonly ConcurrentDictionary<Guid, byte> _busy = new();

    /// <summary>Null if the conversation is already answering a message.</summary>
    public IDisposable? TryTake(Guid conversationId) => _busy.TryAdd(conversationId, 0) ? new Lease(_busy, conversationId) : null;

    private sealed class Lease(ConcurrentDictionary<Guid, byte> busy, Guid conversationId) : IDisposable
    {
        public void Dispose() => busy.TryRemove(conversationId, out _);
    }
}
