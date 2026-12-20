namespace PizzaAgent.Api.Features.Chat.SendMessage;

/// <summary>Reply of the agent. <c>OrderId</c> is the last order of the conversation, if there is one.</summary>
public sealed record SendMessageResponse(Guid ConversationId, string Reply, Guid? OrderId);
