namespace PizzaAgent.Api.Features.Chat.SendMessage;

/// <summary>Without <c>ConversationId</c> a conversation starts. The location is remembered for the rest of it.</summary>
public sealed record SendMessageRequest(Guid? ConversationId, string? Message, ChatLocationRequest? Location);

public sealed record ChatLocationRequest(double? Latitude, double? Longitude);
