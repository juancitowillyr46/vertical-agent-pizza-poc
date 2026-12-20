using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Orders.CreateOrder;

internal static class CreateOrderEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders", async (CreateOrderRequest request, CreateOrderHandler handler, CancellationToken ct) =>
                (await handler.Handle(request, conversationId: null, ct)).ToCreated(order => $"/orders/{order.Id}"))
            .WithValidation<CreateOrderRequest>()
            .WithName("CreateOrder")
            .WithTags("Orders")
            .WithSummary("Create a confirmed order, assigned to the nearest restaurant that covers the location")
            .Produces<CreateOrderResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
