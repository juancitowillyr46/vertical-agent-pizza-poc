namespace PizzaAgent.Api.Domain;

/// <summary>Option of the menu with its final availability: a combo is available only if all its components are.</summary>
public sealed record SellableOption(
    Guid Id,
    string ProductName,
    string Label,
    int Price,
    bool IsAvailable,
    IReadOnlyList<ComboComponent> Components)
{
    public string Name => $"{ProductName} - {Label}";
}

public sealed record ComboComponent(string ProductName, string Label, int Quantity)
{
    public string Name => $"{ProductName} - {Label}";
}
