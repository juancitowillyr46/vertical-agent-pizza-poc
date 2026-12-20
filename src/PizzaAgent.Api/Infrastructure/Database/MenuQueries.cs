using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Database;

internal static class MenuQueries
{
    public static readonly Expression<Func<ProductOption, SellableOption>> ToSellable =
        option => new SellableOption(
            option.Id,
            option.Product.Name,
            option.Label,
            option.Price,
            option.IsAvailable && option.Product.ComboItems.All(item => item.Option.IsAvailable && item.Option.Product.IsActive),
            option.Product.ComboItems
                .OrderBy(item => item.Option.Product.Name)
                .Select(item => new ComboComponent(item.Option.Product.Name, item.Option.Label, item.Quantity))
                .ToList());

    public static async Task<IReadOnlyDictionary<Guid, SellableOption>> LoadSellableAsync(this AppDbContext db, IEnumerable<Guid> optionIds, CancellationToken ct)
    {
        Guid[] ids = [.. optionIds.Distinct()];
        return await db.ProductOptions
            .Where(option => ids.Contains(option.Id) && option.Product.IsActive)
            .Select(ToSellable)
            .ToDictionaryAsync(option => option.Id, ct);
    }
}
