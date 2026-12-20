using System.Text.Json.Serialization;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Features.Menu.GetMenu;

public sealed record GetMenuResponse(IReadOnlyList<MenuItemResponse> Items);

/// <summary>Product of the menu. <c>Includes</c> lists the components and is only present in combos.</summary>
public sealed record MenuItemResponse(
    Guid Id,
    string Name,
    string Category,
    ProductKind Kind,
    IReadOnlyList<MenuOptionResponse> Options,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<MenuComponentResponse>? Includes);

public sealed record MenuOptionResponse(Guid Id, string Label, int Price, bool Available);

public sealed record MenuComponentResponse(string Name, int Quantity);
