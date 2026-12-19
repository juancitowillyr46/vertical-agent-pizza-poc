namespace PizzaAgent.Api.Domain;

public sealed record RequestedLine(Guid OptionId, int Quantity, string? Notes);

public sealed record PricedLine(SellableOption Option, int Quantity, string? Notes);

public sealed record PricedOrder(IReadOnlyList<PricedLine> Lines)
{
    public int Subtotal { get; } = Lines.Sum(line => line.Option.Price * line.Quantity);

    public int TotalWith(int deliveryFee) => Subtotal + deliveryFee;
}

/// <summary>The only place that prices an order; prices always come from the menu, never from the request.</summary>
public static class OrderPricing
{
    /// <summary>With <see cref="MaxQuantity"/> per line, keeps any total within an <c>integer</c>.</summary>
    public const int MaxLines = 50;

    public const int MaxQuantity = 50;

    public static Result<PricedOrder> Price(IReadOnlyList<RequestedLine> requested, IReadOnlyDictionary<Guid, SellableOption> menu)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(menu);

        var lines = new List<PricedLine>(requested.Count);
        foreach (RequestedLine line in requested)
        {
            if (!menu.TryGetValue(line.OptionId, out SellableOption? option))
            {
                return MenuErrors.ProductNotFound(line.OptionId);
            }

            if (!option.IsAvailable)
            {
                return MenuErrors.OptionUnavailable(option);
            }

            lines.Add(new PricedLine(option, line.Quantity, line.Notes));
        }

        return new PricedOrder(lines);
    }
}
