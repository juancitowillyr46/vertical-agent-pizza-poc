using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Orders.CalculateTotal;

public sealed class CalculateTotalHandler(AppDbContext db)
{
    public async Task<Result<CalculateTotalResponse>> Handle(CalculateTotalRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequestedLine[] requested = [.. request.Items!.Select(i => new RequestedLine(i.OptionId, i.Quantity, i.Notes))];
        Result<PricedOrder> pricing = OrderPricing.Price(requested, await db.LoadSellableAsync(requested.Select(l => l.OptionId), ct));
        if (!pricing.IsSuccess)
        {
            return pricing.Error;
        }

        int? deliveryFee = null;
        if (request.RestaurantId is { } restaurantId)
        {
            deliveryFee = await DeliveryFeeOfAsync(restaurantId, ct);
            if (deliveryFee is null)
            {
                return OrderErrors.RestaurantNotFound(restaurantId);
            }
        }

        PricedOrder order = pricing.Value;
        return new CalculateTotalResponse(
            [.. order.Lines.Select(l => new QuoteLineResponse(l.Option.Id, l.Option.Name, l.Quantity, l.Option.Price, l.Notes))],
            order.Subtotal,
            deliveryFee,
            order.TotalWith(deliveryFee ?? 0));
    }

    private Task<int?> DeliveryFeeOfAsync(Guid restaurantId, CancellationToken ct) =>
        db.Restaurants.Where(r => r.Id == restaurantId && r.IsActive).Select(r => (int?)r.DeliveryFee).SingleOrDefaultAsync(ct);
}
