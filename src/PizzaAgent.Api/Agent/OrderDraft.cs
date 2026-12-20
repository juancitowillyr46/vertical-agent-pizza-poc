using System.Text.Json;

namespace PizzaAgent.Api.Agent;

public sealed record DraftItem(Guid OptionId, int Quantity, string? Notes);

public sealed record DraftLocation(double Latitude, double Longitude);

/// <summary>Order being built in a conversation. It only becomes a row in <c>orders</c> when the customer confirms it.</summary>
public sealed record OrderDraft
{
    public IReadOnlyList<DraftItem> Items { get; init; } = [];

    public string? Name { get; init; }

    public string? Phone { get; init; }

    public string? Address { get; init; }

    public DraftLocation? Location { get; init; }

    /// <summary>Last summary the customer has seen. Only an order with this exact summary can be confirmed.</summary>
    public string? ShownSummary { get; init; }

    public static OrderDraft FromJson(string json) => JsonSerializer.Deserialize<OrderDraft>(json) ?? new OrderDraft();

    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Sets the final quantity of an option; zero removes it. Without new notes, the line keeps the ones it had.</summary>
    public OrderDraft WithItem(Guid optionId, int quantity, string? notes)
    {
        DraftItem? current = Items.FirstOrDefault(item => item.OptionId == optionId);
        if (quantity == 0)
        {
            return this with { Items = [.. Items.Where(item => item != current)] };
        }

        var changed = new DraftItem(optionId, quantity, notes ?? current?.Notes);
        return this with
        {
            Items = current is null ? [.. Items, changed] : [.. Items.Select(item => item == current ? changed : item)],
        };
    }

    /// <summary>Removes the products but keeps the customer and the location for the next order.</summary>
    public OrderDraft WithoutOrder() => this with { Items = [], ShownSummary = null };

    /// <summary>What the customer still has to give, in Spanish.</summary>
    public IReadOnlyList<string> Missing()
    {
        (bool IsMissing, string Field)[] fields =
        [
            (Items.Count == 0, "productos"),
            (Location is null, "ubicación"),
            (Name is null, "nombre"),
            (Phone is null, "teléfono"),
            (Address is null, "dirección"),
        ];
        return [.. fields.Where(field => field.IsMissing).Select(field => field.Field)];
    }
}
