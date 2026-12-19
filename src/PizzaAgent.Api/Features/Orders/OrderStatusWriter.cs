using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Orders;

/// <summary>Changes the status of an order and records it in the history, safely against simultaneous changes.</summary>
public sealed class OrderStatusWriter(AppDbContext db, TimeProvider time)
{
    public async Task<Result<Order>> MoveAsync(Guid orderId, OrderStatus next, Func<OrderStatus, Error> rejection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rejection);
        while (true)
        {
            Order? order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, ct);
            if (order is null)
            {
                return OrderErrors.NotFound(orderId);
            }

            if (!order.TryMoveTo(next, time.GetUtcNow().UtcDateTime))
            {
                return rejection(order.Status);
            }

            try
            {
                await db.SaveChangesAsync(ct);
                return order;
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another request moved the order first: decide again from its new status. Ends because statuses never go back.
                db.ChangeTracker.Clear();
            }
        }
    }
}
