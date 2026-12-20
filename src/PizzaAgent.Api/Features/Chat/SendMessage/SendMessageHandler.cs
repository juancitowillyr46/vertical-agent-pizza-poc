using PizzaAgent.Api.Agent;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Features.Chat.SendMessage;

public sealed class SendMessageHandler(AgentService agent)
{
    public async Task<Result<SendMessageResponse>> Handle(SendMessageRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        DraftLocation? location = request.Location is { } given ? new DraftLocation(given.Latitude!.Value, given.Longitude!.Value) : null;
        Result<AgentReply> reply = await agent.ReplyAsync(request.ConversationId, request.Message!, location, ct);
        return reply.IsSuccess
            ? new SendMessageResponse(reply.Value.ConversationId, reply.Value.Text, reply.Value.OrderId)
            : reply.Error;
    }
}
