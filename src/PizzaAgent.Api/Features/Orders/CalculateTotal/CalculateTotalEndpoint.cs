using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Orders.CalculateTotal;

internal static class CalculateTotalEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/quotes", async (CalculateTotalRequest request, CalculateTotalHandler handler, CancellationToken ct) =>
                (await handler.Handle(request, ct)).ToOk())
            .WithValidation<CalculateTotalRequest>()
            .WithName("CalculateTotal")
            .WithTags("Orders")
            .WithSummary("Lines, subtotal, delivery fee and total of an order, without creating it")
            .Produces<CalculateTotalResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
