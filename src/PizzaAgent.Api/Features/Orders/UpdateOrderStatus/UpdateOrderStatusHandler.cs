using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Orders.UpdateOrderStatus;

public sealed class UpdateOrderStatusHandler(OrderStatusWriter writer)
{
    public async Task<Result<UpdateOrderStatusResponse>> Handle(Guid id, UpdateOrderStatusRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        OrderStatus next = request.Status!.Value;
        Result<Order> moved = await writer.MoveAsync(id, next, current => OrderErrors.InvalidTransition(current, next), ct);
        return moved.IsSuccess ? new UpdateOrderStatusResponse(moved.Value.Id, moved.Value.Status) : moved.Error;
    }
}
