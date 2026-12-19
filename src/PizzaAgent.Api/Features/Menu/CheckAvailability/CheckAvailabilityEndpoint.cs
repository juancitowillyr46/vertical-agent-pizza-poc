using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Menu.CheckAvailability;

internal static class CheckAvailabilityEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/menu/options/{optionId}/availability", async ([AsParameters] CheckAvailabilityRequest request, CheckAvailabilityHandler handler, CancellationToken ct) =>
                (await handler.Handle(request, ct)).ToOk())
            .WithValidation<CheckAvailabilityRequest>()
            .WithName("CheckAvailability")
            .WithTags("Menu")
            .WithSummary("Whether a menu option can be ordered now")
            .Produces<CheckAvailabilityResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
