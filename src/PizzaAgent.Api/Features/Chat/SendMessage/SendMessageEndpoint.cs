using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Chat.SendMessage;

internal static class SendMessageEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/chat", async (SendMessageRequest request, SendMessageHandler handler, CancellationToken ct) =>
                (await handler.Handle(request, ct)).ToOk())
            .WithValidation<SendMessageRequest>()
            .WithName("SendMessage")
            .WithTags("Chat")
            .WithSummary("Send a message to the agent. With a local model on a CPU, a reply can take more than a minute")
            .Produces<SendMessageResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
}
