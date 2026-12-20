using PizzaAgent.Api.Domain;

namespace PizzaAgent.UnitTests;

public sealed class OrderStatusTransitionsTests
{
    private static readonly HashSet<(OrderStatus Current, OrderStatus Next)> Allowed =
    [
        (OrderStatus.Confirmed, OrderStatus.Preparing),
        (OrderStatus.Confirmed, OrderStatus.Cancelled),
        (OrderStatus.Preparing, OrderStatus.OnTheWay),
        (OrderStatus.Preparing, OrderStatus.Cancelled),
        (OrderStatus.OnTheWay, OrderStatus.Delivered),
    ];

    public static TheoryData<OrderStatus, OrderStatus> EveryPair()
    {
        var pairs = new TheoryData<OrderStatus, OrderStatus>();
        foreach (OrderStatus current in Enum.GetValues<OrderStatus>())
        {
            foreach (OrderStatus next in Enum.GetValues<OrderStatus>())
            {
                pairs.Add(current, next);
            }
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(EveryPair))]
    public void Only_the_documented_transitions_are_allowed(OrderStatus current, OrderStatus next) =>
        Assert.Equal(Allowed.Contains((current, next)), OrderStatusTransitions.IsAllowed(current, next));
}
