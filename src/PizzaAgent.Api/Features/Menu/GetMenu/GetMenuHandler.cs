using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Menu.GetMenu;

public sealed class GetMenuHandler(AppDbContext db)
{
    public async Task<GetMenuResponse> Handle(string? category, CancellationToken ct)
    {
        List<Product> products = await ActiveProducts(category)
            .AsNoTracking()
            .Include(p => p.Options.OrderBy(o => o.Price))
            .OrderBy(p => p.Category).ThenBy(p => p.Name)
            .ToListAsync(ct);
        IReadOnlyDictionary<Guid, SellableOption> sellable = await db.LoadSellableAsync(products.SelectMany(p => p.Options).Select(o => o.Id), ct);

        return new GetMenuResponse([.. products.Select(p => ToItem(p, [.. p.Options.Select(o => sellable[o.Id])]))]);
    }

    private IQueryable<Product> ActiveProducts(string? category)
    {
        IQueryable<Product> active = db.Products.Where(p => p.IsActive);
        if (string.IsNullOrWhiteSpace(category))
        {
            return active;
        }

        string lowercaseCategory = category.Trim().ToLowerInvariant();
        return active.Where(p => p.Category == lowercaseCategory);
    }

    private static MenuItemResponse ToItem(Product product, IReadOnlyList<SellableOption> options) =>
        new(
            product.Id,
            product.Name,
            product.Category,
            product.Kind,
            [.. options.Select(o => new MenuOptionResponse(o.Id, o.Label, o.Price, o.IsAvailable))],
            product.Kind == ProductKind.Combo
                ? [.. options.Take(1).SelectMany(o => o.Components).Select(c => new MenuComponentResponse(c.Name, c.Quantity))]
                : null);
}
