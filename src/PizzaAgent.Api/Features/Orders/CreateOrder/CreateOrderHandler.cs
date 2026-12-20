using System.Text.Json;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;
using PizzaAgent.Api.Infrastructure.Geo;

namespace PizzaAgent.Api.Features.Orders.CreateOrder;

public sealed class CreateOrderHandler(AppDbContext db, TimeProvider time)
{
    public async Task<Result<CreateOrderResponse>> Handle(CreateOrderRequest request, Guid? conversationId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Confirmed)
        {
            return OrderErrors.ConfirmationRequired;
        }

        Result<PricedOrder> pricing = await db.PriceAsync(request.Items!.Select(i => new RequestedLine(i.OptionId, i.Quantity, i.Notes)), ct);
        if (!pricing.IsSuccess)
        {
            return pricing.Error;
        }

        IReadOnlyList<CoveringRestaurant> covering = await db.FindCoveringAsync(request.Location!.Latitude!.Value, request.Location.Longitude!.Value, ct);
        if (covering.Count == 0)
        {
            return CoverageErrors.ZoneNotCovered;
        }

        CoveringRestaurant nearest = covering[0];
        Order order = BuildOrder(request, conversationId, pricing.Value, nearest);
        order.Confirm(time.GetUtcNow().UtcDateTime);
        db.Add(order);
        await db.SaveChangesAsync(ct);
        return ToResponse(order, pricing.Value, nearest);
    }

    private static Order BuildOrder(CreateOrderRequest request, Guid? conversationId, PricedOrder priced, CoveringRestaurant restaurant) =>
        new()
        {
            ConversationId = conversationId,
            CustomerName = request.Customer!.Name!.Trim(),
            CustomerPhone = request.Customer.Phone!,
            Address = request.Address!.Trim(),
            RestaurantId = restaurant.Id,
            DeliveryLatitude = request.Location!.Latitude!.Value,
            DeliveryLongitude = request.Location.Longitude!.Value,
            DistanceKm = restaurant.RoundedDistanceKm,
            Subtotal = priced.Subtotal,
            DeliveryFee = restaurant.DeliveryFee,
            Total = priced.TotalWith(restaurant.DeliveryFee),
            Items = [.. priced.Lines.Select(ToSnapshot)],
        };

    private static OrderItem ToSnapshot(PricedLine line) =>
        new()
        {
            OptionId = line.Option.Id,
            ProductName = line.Option.ProductName,
            OptionLabel = line.Option.Label,
            Quantity = line.Quantity,
            UnitPrice = line.Option.Price,
            Notes = line.Notes,
            Contents = line.Option.Components.Count == 0
                ? null
                : JsonSerializer.Serialize(line.Option.Components.Select(c => new { name = c.Name, quantity = c.Quantity })),
        };

    private static CreateOrderResponse ToResponse(Order order, PricedOrder priced, CoveringRestaurant restaurant) =>
        new(
            order.Id,
            order.Status,
            new RestaurantResponse(restaurant.Id, restaurant.Name, restaurant.RoundedDistanceKm),
            [.. priced.Lines.Select(l => new OrderLineResponse(l.Option.Id, l.Option.Name, l.Quantity, l.Option.Price, l.Notes))],
            order.Subtotal,
            order.DeliveryFee,
            order.Total,
            order.CreatedAt);
}
