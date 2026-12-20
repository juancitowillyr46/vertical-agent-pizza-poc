using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Features.Orders.CalculateTotal;
using PizzaAgent.Api.Infrastructure.Database;
using PizzaAgent.Api.Infrastructure.Geo;

namespace PizzaAgent.Api.Agent;

/// <param name="State">Short description of the order for the model.</param>
/// <param name="Summary">Summary for the customer; null while something is missing or wrong.</param>
/// <param name="IsOutOfCoverage">Whether no restaurant delivers to the shared location.</param>
public sealed record DraftEvaluation(string State, string? Summary, bool IsOutOfCoverage);

/// <summary>Prices the draft and checks its coverage, so neither depends on the model.</summary>
public sealed class DraftEvaluator(AppDbContext db, CalculateTotalHandler calculateTotal)
{
    public const string SummaryTitle = "Resumen de tu pedido:";

    public async Task<DraftEvaluation> EvaluateAsync(OrderDraft draft, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(draft);
        IReadOnlyList<CoveringRestaurant> covering = draft.Location is { } location
            ? await db.FindCoveringAsync(location.Latitude, location.Longitude, ct)
            : [];
        CoveringRestaurant? nearest = covering.Count > 0 ? covering[0] : null;
        Result<CalculateTotalResponse>? quote = draft.Items.Count == 0
            ? (Result<CalculateTotalResponse>?)null
            : await calculateTotal.Handle(
                new CalculateTotalRequest([.. draft.Items.Select(item => new QuoteItemRequest(item.OptionId, item.Quantity, item.Notes))], nearest?.Id),
                ct);

        string? summary = quote is { IsSuccess: true } priced && nearest is not null && draft.Missing().Count == 0
            ? Summarize(draft, priced.Value, nearest)
            : null;
        return new DraftEvaluation(string.Join(' ', Describe(draft, quote, nearest, summary)), summary, draft.Location is not null && nearest is null);
    }

    private static IEnumerable<string> Describe(OrderDraft draft, Result<CalculateTotalResponse>? quote, CoveringRestaurant? nearest, string? summary)
    {
        yield return quote switch
        {
            null => "Pedido vacío.",
            { IsSuccess: true } priced => $"Pedido: {string.Join("; ", priced.Value.Lines.Select(Describe))}.",
            { } failed => $"Problema con el pedido: {failed.Error.Detail}",
        };

        if (draft.Location is not null)
        {
            yield return nearest is null
                ? "La ubicación está fuera de cobertura: no se puede entregar ahí. Pide otra ubicación."
                : "Ubicación con cobertura.";
        }

        IReadOnlyList<string> missing = draft.Missing();
        if (missing.Count > 0)
        {
            yield return $"Falta: {string.Join(", ", missing)}.";
        }

        if (summary is not null && quote is { IsSuccess: true } complete)
        {
            yield return $"Total con domicilio: {Spanish.Money(complete.Value.Total)}.";
            yield return summary == draft.ShownSummary
                ? "Resumen mostrado. Si cambia algo, usa set_item ahora. Si acepta, usa confirm_order ahora. Si lo cancela, usa cancel_order ahora."
                : "Pedido completo: el sistema mostrará el resumen.";
        }
    }

    private static string Describe(QuoteLineResponse line) =>
        $"{line.Quantity} x {line.Name}{(line.Notes is null ? "" : $" ({line.Notes})")}";

    private static string Summarize(OrderDraft draft, CalculateTotalResponse quote, CoveringRestaurant restaurant) =>
        string.Join('\n',
        [
            SummaryTitle,
            .. quote.Lines.Select(line => $"- {Describe(line)}: {Spanish.Money(line.UnitPrice * line.Quantity)}"),
            $"Subtotal: {Spanish.Money(quote.Subtotal)}",
            $"Domicilio desde {restaurant.Name}: {Spanish.Money(restaurant.DeliveryFee)}",
            $"Total: {Spanish.Money(quote.Total)}",
            $"Entrega: {draft.Name}, {draft.Phone}, {draft.Address}",
            "¿Lo confirmas?",
        ]);
}
