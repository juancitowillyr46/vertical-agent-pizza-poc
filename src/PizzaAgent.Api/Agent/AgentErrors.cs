using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Agent;

internal static class AgentErrors
{
    public static readonly Error ConversationBusy = new(
        "conversation_busy",
        "Conversation busy",
        "The previous message of this conversation is still being answered. Wait for its reply.",
        StatusCodes.Status409Conflict);

    public static Error ConversationNotFound(Guid id) => new(
        "conversation_not_found",
        "Conversation not found",
        $"There is no conversation with id '{id}'. Omit conversationId to start a new one.",
        StatusCodes.Status404NotFound);

    /// <summary>Error that only the model reads, so its detail is written in the language of the conversation.</summary>
    public static Error Tool(string code, string title, string detail) => new(code, title, detail, StatusCodes.Status422UnprocessableEntity);
}
