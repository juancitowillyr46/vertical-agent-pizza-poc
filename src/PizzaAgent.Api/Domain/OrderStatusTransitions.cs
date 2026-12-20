namespace PizzaAgent.Api.Domain;

public static class OrderStatusTransitions
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> NextByCurrent = new()
    {
        [OrderStatus.Confirmed] = [OrderStatus.Preparing, OrderStatus.Cancelled],
        [OrderStatus.Preparing] = [OrderStatus.OnTheWay, OrderStatus.Cancelled],
        [OrderStatus.OnTheWay] = [OrderStatus.Delivered],
    };

    public static IReadOnlyList<OrderStatus> NextOf(OrderStatus current) => NextByCurrent.GetValueOrDefault(current, []);

    public static bool IsAllowed(OrderStatus current, OrderStatus next) => NextOf(current).Contains(next);
}
