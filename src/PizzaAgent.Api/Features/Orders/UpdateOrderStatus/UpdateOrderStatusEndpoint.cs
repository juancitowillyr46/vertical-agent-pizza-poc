using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Orders.UpdateOrderStatus;

internal static class UpdateOrderStatusEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPatch("/orders/{id}/status", async (Guid id, UpdateOrderStatusRequest request, UpdateOrderStatusHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, request, ct)).ToOk())
            .WithValidation<UpdateOrderStatusRequest>()
            .WithName("UpdateOrderStatus")
            .WithTags("Back-office")
            .WithSummary("Move an order to its next status (back-office only, not a function of the agent)")
            .Produces<UpdateOrderStatusResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}
