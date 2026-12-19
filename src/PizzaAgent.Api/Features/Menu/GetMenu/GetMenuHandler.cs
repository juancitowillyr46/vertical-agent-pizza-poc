using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Menu.GetMenu;

public sealed class GetMenuHandler(AppDbContext db)
{
    public async Task<GetMenuResponse> Handle(string? category, CancellationToken ct)
    {
        List<MenuProduct> products = await ActiveProducts(category)
            .OrderBy(p => p.Category).ThenBy(p => p.Name)
            .Select(p => new MenuProduct(
                p.Id,
                p.Name,
                p.Category,
                p.Kind,
                p.Options.AsQueryable().OrderBy(o => o.Price).Select(MenuQueries.ToSellable).ToList()))
            .AsSingleQuery()
            .ToListAsync(ct);

        return new GetMenuResponse([.. products.Select(ToItem)]);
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

    private static MenuItemResponse ToItem(MenuProduct product) =>
        new(
            product.Id,
            product.Name,
            product.Category,
            product.Kind,
            [.. product.Options.Select(o => new MenuOptionResponse(o.Id, o.Label, o.Price, o.IsAvailable))],
            product.Kind == ProductKind.Combo
                ? [.. product.Options.Take(1).SelectMany(o => o.Components).Select(c => new MenuComponentResponse(c.Name, c.Quantity))]
                : null);

    private sealed record MenuProduct(Guid Id, string Name, string Category, ProductKind Kind, IReadOnlyList<SellableOption> Options);
}
