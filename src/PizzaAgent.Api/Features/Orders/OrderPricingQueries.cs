using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Orders;

internal static class OrderPricingQueries
{
    public static async Task<Result<PricedOrder>> PriceAsync(this AppDbContext db, IEnumerable<RequestedLine> lines, CancellationToken ct)
    {
        RequestedLine[] requested = [.. lines];
        return OrderPricing.Price(requested, await db.LoadSellableAsync(requested.Select(line => line.OptionId), ct));
    }
}
