namespace PizzaAgent.Api.Features.Menu.GetMenu;

internal static class GetMenuEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/menu", async (string? category, GetMenuHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.Handle(category, ct)))
            .WithName("GetMenu")
            .WithTags("Menu")
            .WithSummary("Menu with prices and availability, optionally filtered by category")
            .Produces<GetMenuResponse>();
}
