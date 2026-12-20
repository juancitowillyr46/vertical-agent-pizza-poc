using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Agent;

/// <summary>Data of the message being answered that the functions read and change.</summary>
public sealed class AgentTurn(Conversation conversation, MenuCatalog menu, string message, string customerSaid, string? lastReply)
{
    public Conversation Conversation { get; } = conversation;

    public MenuCatalog Menu { get; } = menu;

    /// <summary>Message being answered.</summary>
    public string Message { get; } = message;

    /// <summary>Every message of the customer, with the one being answered.</summary>
    public string CustomerSaid { get; } = customerSaid;

    public string? LastReply { get; } = lastReply;

    /// <summary>Messages of the customer and last reply of the agent.</summary>
    public string Spoken => $"{CustomerSaid} {LastReply}";

    /// <summary>Options the code took out because the customer swapped them. The model may ask for it too.</summary>
    public HashSet<Guid> SwappedOut { get; } = [];

    public OrderDraft Draft
    {
        get => OrderDraft.FromJson(Conversation.Draft);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Conversation.Draft = value.ToJson();
        }
    }
}
