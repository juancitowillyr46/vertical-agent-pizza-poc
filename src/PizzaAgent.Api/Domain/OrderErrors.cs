namespace PizzaAgent.Api.Domain;

internal static class OrderErrors
{
    public static Error RestaurantNotFound(Guid id) => new(
        "restaurant_not_found",
        "Restaurant not found",
        $"There is no active restaurant with id '{id}'. Use an id returned by the coverage check.",
        StatusCodes.Status422UnprocessableEntity);
}
