using System.Text.Json;

namespace PizzaAgent.Api.Domain;

internal static class OrderErrors
{
    public static readonly Error ConfirmationRequired = new(
        "confirmation_required",
        "Confirmation required",
        "The customer has not confirmed the order summary. Show the summary and total, and ask for confirmation before creating the order.",
        StatusCodes.Status422UnprocessableEntity);

    public static Error RestaurantNotFound(Guid id) => new(
        "restaurant_not_found",
        "Restaurant not found",
        $"There is no active restaurant with id '{id}'. Use an id returned by the coverage check.",
        StatusCodes.Status422UnprocessableEntity);

    public static Error NotFound(Guid id) => new(
        "order_not_found",
        "Order not found",
        $"There is no order with id '{id}'.",
        StatusCodes.Status404NotFound);

    public static Error NotModifiable(OrderStatus current) => new(
        "order_not_modifiable",
        "Order not modifiable",
        $"The order is '{Code(current)}' and can no longer be cancelled.",
        StatusCodes.Status409Conflict);

    public static Error InvalidTransition(OrderStatus current, OrderStatus next)
    {
        IReadOnlyList<OrderStatus> allowed = OrderStatusTransitions.NextOf(current);
        string hint = allowed.Count == 0 ? "It is a final status." : $"Allowed next statuses: {string.Join(", ", allowed.Select(Code))}.";
        return new(
            "invalid_status_transition",
            "Invalid status transition",
            $"An order cannot go from '{Code(current)}' to '{Code(next)}'. {hint}",
            StatusCodes.Status409Conflict);
    }

    private static string Code(OrderStatus status) => JsonNamingPolicy.SnakeCaseLower.ConvertName(status.ToString());
}
