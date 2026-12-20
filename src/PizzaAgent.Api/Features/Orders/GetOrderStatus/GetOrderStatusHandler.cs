using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Orders.GetOrderStatus;

public sealed class GetOrderStatusHandler(AppDbContext db)
{
    public async Task<Result<GetOrderStatusResponse>> Handle(Guid id, CancellationToken ct) =>
        await db.Orders.Where(o => o.Id == id).Select(o => new GetOrderStatusResponse(o.Id, o.Status)).SingleOrDefaultAsync(ct) is { } order
            ? order
            : OrderErrors.NotFound(id);
}
