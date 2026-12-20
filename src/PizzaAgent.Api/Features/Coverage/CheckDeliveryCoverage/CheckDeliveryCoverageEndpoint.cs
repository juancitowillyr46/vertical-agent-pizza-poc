using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Coverage.CheckDeliveryCoverage;

internal static class CheckDeliveryCoverageEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/coverage/checks", async (CheckDeliveryCoverageRequest request, CheckDeliveryCoverageHandler handler, CancellationToken ct) =>
                (await handler.Handle(request, ct)).ToOk())
            .WithValidation<CheckDeliveryCoverageRequest>()
            .WithName("CheckDeliveryCoverage")
            .WithTags("Coverage")
            .WithSummary("Restaurants that deliver to a location, nearest first")
            .Produces<CheckDeliveryCoverageResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
