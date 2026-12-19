using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Orders.CancelOrder;

internal static class CancelOrderEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{id}/cancellation", async (Guid id, CancelOrderHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, ct)).ToOk())
            .WithName("CancelOrder")
            .WithTags("Orders")
            .WithSummary("Cancel an order that is not on the way yet")
            .Produces<CancelOrderResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}
