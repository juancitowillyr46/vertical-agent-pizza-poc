using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Agent;

public sealed record LastOrder(Guid Id, OrderStatus Status, int Total);

public sealed class ConversationStore(AppDbContext db, TimeProvider time)
{
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Conversation Start()
    {
        var conversation = new Conversation { Id = Guid.NewGuid(), LastActivityAt = Now, CreatedAt = Now };
        db.Add(conversation);
        return conversation;
    }

    public Task<Conversation?> FindAsync(Guid id, CancellationToken ct) => db.Conversations.SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Message>> HistoryAsync(Guid conversationId, int count, CancellationToken ct)
    {
        List<Message> latest = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
        latest.Reverse();
        return latest;
    }

    /// <summary>Functions that worked since the given moment.</summary>
    public async Task<IReadOnlyList<ToolCall>> ToolCallsAsync(Guid conversationId, DateTime since, CancellationToken ct) =>
        await db.Set<ToolCall>().AsNoTracking()
            .Where(c => c.ConversationId == conversationId && !c.IsError && c.CreatedAt >= since)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

    public Task<LastOrder?> LastOrderAsync(Guid conversationId, CancellationToken ct) =>
        db.Orders.Where(o => o.ConversationId == conversationId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new LastOrder(o.Id, o.Status, o.Total))
            .FirstOrDefaultAsync(ct);

    public Task SaveMessageAsync(Conversation conversation, MessageRole role, string content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        conversation.LastActivityAt = Now;
        db.Add(new Message { ConversationId = conversation.Id, Role = role, Content = content, CreatedAt = Now });
        return db.SaveChangesAsync(ct);
    }

    /// <summary>Saves the call together with the changes it made to the draft.</summary>
    public Task SaveToolCallAsync(Guid conversationId, string name, IDictionary<string, object?>? arguments, ToolOutcome outcome, TimeSpan duration, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        db.Add(new ToolCall
        {
            ConversationId = conversationId,
            ToolName = name,
            Arguments = JsonSerializer.Serialize(arguments ?? new Dictionary<string, object?>()),
            Result = JsonSerializer.Serialize(outcome.Text),
            IsError = outcome.IsError,
            DurationMs = (int)duration.TotalMilliseconds,
            CreatedAt = Now,
        });
        return db.SaveChangesAsync(ct);
    }
}
