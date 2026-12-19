using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Orders.CancelOrder;

public sealed class CancelOrderHandler(OrderStatusWriter writer)
{
    public async Task<Result<CancelOrderResponse>> Handle(Guid id, CancellationToken ct)
    {
        Result<Order> moved = await writer.MoveAsync(id, OrderStatus.Cancelled, OrderErrors.NotModifiable, ct);
        return moved.IsSuccess ? new CancelOrderResponse(moved.Value.Id, moved.Value.Status) : moved.Error;
    }
}
