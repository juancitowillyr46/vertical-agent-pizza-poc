using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Menu.CheckAvailability;

public sealed class CheckAvailabilityHandler(AppDbContext db)
{
    public async Task<Result<CheckAvailabilityResponse>> Handle(CheckAvailabilityRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (await db.LoadSellableAsync([request.OptionId], ct)).TryGetValue(request.OptionId, out SellableOption? option)
            ? new CheckAvailabilityResponse(option.IsAvailable)
            : MenuErrors.ProductNotFound(request.OptionId);
    }
}
