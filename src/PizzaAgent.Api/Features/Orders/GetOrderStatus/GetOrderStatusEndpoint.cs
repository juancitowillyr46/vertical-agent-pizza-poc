using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Orders.GetOrderStatus;

internal static class GetOrderStatusEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/orders/{id}", async (Guid id, GetOrderStatusHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, ct)).ToOk())
            .WithName("GetOrderStatus")
            .WithTags("Orders")
            .WithSummary("Current status of an order")
            .Produces<GetOrderStatusResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
