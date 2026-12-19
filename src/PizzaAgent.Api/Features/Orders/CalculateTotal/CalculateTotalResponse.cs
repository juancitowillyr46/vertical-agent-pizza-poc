namespace PizzaAgent.Api.Features.Orders.CalculateTotal;

/// <summary>Amounts in COP. <c>DeliveryFee</c> is null while no restaurant was given; then <c>Total</c> equals <c>Subtotal</c>.</summary>
public sealed record CalculateTotalResponse(IReadOnlyList<QuoteLineResponse> Lines, int Subtotal, int? DeliveryFee, int Total);

public sealed record QuoteLineResponse(Guid OptionId, string Name, int Quantity, int UnitPrice, string? Notes);
