namespace PizzaAgent.Api.Domain;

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
