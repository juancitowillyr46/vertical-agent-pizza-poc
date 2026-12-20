using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Agent;

/// <summary>Data of the message being answered that the functions read and change.</summary>
public sealed class AgentTurn(Conversation conversation, MenuCatalog menu, string spoken)
{
    public Conversation Conversation { get; } = conversation;

    public MenuCatalog Menu { get; } = menu;

    /// <summary>Messages of the customer and last reply of the agent.</summary>
    public string Spoken { get; } = spoken;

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
