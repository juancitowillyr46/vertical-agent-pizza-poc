namespace PizzaAgent.Api.Domain;

internal static class CoverageErrors
{
    public static readonly Error ZoneNotCovered = new(
        "delivery_zone_not_covered",
        "Delivery zone not covered",
        "No restaurant delivers to this location. Ask the customer for another delivery location.",
        StatusCodes.Status422UnprocessableEntity);
}
