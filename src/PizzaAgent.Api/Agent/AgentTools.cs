using System.Globalization;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.AI;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Features.Orders.CancelOrder;
using PizzaAgent.Api.Features.Orders.CreateOrder;
using PizzaAgent.Api.Features.Orders.GetOrderStatus;

namespace PizzaAgent.Api.Agent;

/// <param name="Text">What the model reads.</param>
/// <param name="IsError">Whether the function did nothing.</param>
/// <param name="FinalReply">Reply for the customer that needs no more calls to the model.</param>
public sealed record ToolOutcome(string Text, bool IsError = false, string? FinalReply = null);

/// <summary>Functions the model can ask for. They validate everything: the model only proposes.</summary>
public sealed class AgentTools(
    ConversationStore store,
    DraftEvaluator evaluator,
    CreateOrderHandler createOrder,
    GetOrderStatusHandler getOrderStatus,
    CancelOrderHandler cancelOrder,
    IValidator<CreateOrderRequest> orderValidator)
{
    public const string SetItemName = "set_item";

    public const string ConfirmOrderName = "confirm_order";

    public const string CancelOrderName = "cancel_order";

    public const string GetOrderStatusName = "get_order_status";

    private const string NoParameters = """{"type":"object","properties":{},"required":[]}""";

    private static readonly Error NoOrder = AgentErrors.Tool("order_not_found", "Order not found", "El cliente no tiene ningún pedido.");

    public static IList<AITool> Declarations { get; } =
    [
        Declare(SetItemName, "Agrega, cambia o quita un producto del pedido. Una llamada por producto.", """
            {"type":"object","properties":{
              "product":{"type":"string","description":"Producto que pidió el cliente"},
              "size":{"type":"string","description":"Tamaño que pidió, si tiene varios"},
              "quantity":{"type":"integer","description":"Cantidad final; 0 lo quita"},
              "notes":{"type":"string","description":"Petición especial, como sin cebolla"}},
             "required":["product","quantity"]}
            """),
        Declare("set_customer", "Guarda los datos del cliente que haya dado.", """
            {"type":"object","properties":{"name":{"type":"string"},"phone":{"type":"string"},"address":{"type":"string"}},"required":[]}
            """),
        Declare(ConfirmOrderName, "Crea el pedido cuando el cliente acepta el resumen.", NoParameters),
        Declare(GetOrderStatusName, "Consulta el estado del último pedido.", NoParameters),
        Declare(CancelOrderName, "Cancela el pedido cuando el cliente lo pide.", NoParameters),
    ];

    public async Task<ToolOutcome> RunAsync(FunctionCallContent call, AgentTurn turn, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(turn);
        return call.Name switch
        {
            SetItemName => SetItem(call, turn),
            "set_customer" => SetCustomer(call, turn),
            ConfirmOrderName => await ConfirmAsync(turn, ct),
            GetOrderStatusName => await StatusAsync(turn, ct),
            CancelOrderName => await CancelAsync(turn, ct),
            _ => Failed(AgentErrors.Tool("unknown_function", "Unknown function", $"La función '{call.Name}' no existe.")),
        };
    }

    private ToolOutcome SetItem(FunctionCallContent call, AgentTurn turn)
    {
        if (Text(call, "product") is not { } product)
        {
            return Failed(Invalid("Falta product."));
        }

        if (!int.TryParse(Text(call, "quantity"), NumberStyles.None, CultureInfo.InvariantCulture, out int quantity) || quantity > OrderPricing.MaxQuantity)
        {
            return Failed(Invalid($"quantity debe ser un entero entre 0 y {OrderPricing.MaxQuantity}."));
        }

        Result<MenuMatch> found = turn.Menu.Find(product, Text(call, "size"), turn.Draft, turn.Spoken);
        if (!found.IsSuccess)
        {
            return Failed(found.Error);
        }

        MenuMatch option = found.Value;
        if (quantity > 0 && !option.Available)
        {
            return Failed(AgentErrors.Tool("option_unavailable", "Option unavailable", $"{option.Name} está agotada. Ofrece otra opción del menú."));
        }

        if (quantity > 0 && turn.Menu.FindUnsaidSize(option.OptionId, turn.Draft, turn.CustomerSaid, turn.LastReply) is { } unsaid)
        {
            return Failed(unsaid);
        }

        if (quantity == 0 && turn.Draft.Items.All(item => item.OptionId != option.OptionId))
        {
            if (turn.SwappedOut.Contains(option.OptionId))
            {
                return new ToolOutcome($"Quitado: {option.Name}.{MissingText(turn.Draft)}");
            }

            return Failed(AgentErrors.Tool("item_not_in_order", "Item not in order", $"{option.Name} no está en el pedido."));
        }

        // The model adds the new product and forgets to remove the old one.
        MenuSwap? swap = quantity > 0 ? turn.Menu.FindSwapped(option.OptionId, turn.Draft, turn.Message) : null;
        string? notes = Text(call, "notes") ?? (swap is { IsSameProduct: true } ? swap.Item.Notes : null);
        OrderDraft changed = (swap is null ? turn.Draft : turn.Draft.WithItem(swap.Item.OptionId, 0, null)).WithItem(option.OptionId, quantity, notes);
        if (FindErrors(changed, "Items[") is { } error)
        {
            return Failed(error);
        }

        turn.Draft = changed;
        string line = quantity == 0 ? $"Quitado: {option.Name}" : $"Guardado: {quantity} x {option.Name}{(notes is null ? "" : $" ({notes})")}";
        if (swap is not null)
        {
            turn.SwappedOut.Add(swap.Item.OptionId);
            line += $". Quitado: {swap.Name}";
        }

        return new ToolOutcome($"{line}.{MissingText(changed)}");
    }

    private ToolOutcome SetCustomer(FunctionCallContent call, AgentTurn turn)
    {
        string? name = Text(call, "name");
        string? phone = Text(call, "phone") is { } written ? string.Concat(written.Where(c => !" -().".Contains(c, StringComparison.Ordinal))) : null;

        // With a shared location the model tends to save "Esta es mi ubicación" as the address.
        string? address = Text(call, "address") is { } place && !place.Contains("ubicación", StringComparison.OrdinalIgnoreCase) ? place : null;

        // The model makes up a whole customer when it has none.
        string[] unsaid = [.. new[] { name, phone, address }.OfType<string>().Where(value => !Spanish.IsSaid(value, turn.CustomerSaid))];
        if (unsaid.Length > 0)
        {
            return Failed(AgentErrors.Tool(
                "data_not_given",
                "Data not given",
                $"El cliente no dijo: {string.Join("; ", unsaid)}. Guarda solo lo que escribió, con sus palabras, y pídele lo que falte."));
        }

        (string? Value, string Property)[] given = [(name, "Customer.Name"), (phone, "Customer.Phone"), (address, "Address")];
        string[] properties = [.. given.Where(field => field.Value is not null).Select(field => field.Property)];
        if (properties.Length == 0)
        {
            return Failed(Invalid("No hay datos nuevos del cliente."));
        }

        OrderDraft current = turn.Draft;
        OrderDraft changed = current with { Name = name ?? current.Name, Phone = phone ?? current.Phone, Address = address ?? current.Address };
        if (FindErrors(changed, properties) is { } error)
        {
            return Failed(error);
        }

        turn.Draft = changed;
        return new ToolOutcome($"Datos guardados.{MissingText(changed)}");
    }

    private async Task<ToolOutcome> ConfirmAsync(AgentTurn turn, CancellationToken ct)
    {
        OrderDraft draft = turn.Draft;
        DraftEvaluation evaluation = await evaluator.EvaluateAsync(draft, ct);
        if (evaluation.Summary is null)
        {
            return Failed(AgentErrors.Tool("order_incomplete", "Order incomplete", $"El pedido no se puede crear todavía. {evaluation.State}"));
        }

        if (evaluation.Summary != draft.ShownSummary)
        {
            return Failed(AgentErrors.Tool(
                "confirmation_required",
                "Confirmation required",
                "El cliente aún no ha visto este resumen. El sistema se lo mostrará ahora: pídele que lo revise."));
        }

        if (FindErrors(draft) is { } error)
        {
            return Failed(error);
        }

        // The handler saves the order and the emptied draft at once, so a repeated "yes" finds nothing to confirm.
        turn.Draft = draft.WithoutOrder();
        Result<CreateOrderResponse> created = await createOrder.Handle(ToRequest(draft), turn.Conversation.Id, ct);
        if (!created.IsSuccess)
        {
            turn.Draft = draft;
            return Failed(created.Error);
        }

        CreateOrderResponse order = created.Value;
        return new ToolOutcome(
            "Pedido creado.",
            FinalReply: $"¡Listo! Tu pedido #{ShortId(order.Id)} quedó confirmado. Total: {Spanish.Money(order.Total)}. Te aviso cuando cambie de estado.");
    }

    private async Task<ToolOutcome> StatusAsync(AgentTurn turn, CancellationToken ct)
    {
        if (await store.LastOrderAsync(turn.Conversation.Id, ct) is not { } last)
        {
            return Failed(NoOrder);
        }

        Result<GetOrderStatusResponse> order = await getOrderStatus.Handle(last.Id, ct);
        if (!order.IsSuccess)
        {
            return Failed(order.Error);
        }

        // Final: the model tends to make up how the order is going.
        string status = $"pedido #{ShortId(last.Id)} está {Spanish.Status(order.Value.Status)}.";
        return new ToolOutcome($"El {status}", FinalReply: $"Tu {status}");
    }

    private async Task<ToolOutcome> CancelAsync(AgentTurn turn, CancellationToken ct)
    {
        if (turn.Draft.Items.Count > 0)
        {
            turn.Draft = turn.Draft.WithoutOrder();
            return new ToolOutcome("Pedido sin confirmar cancelado.");
        }

        if (await store.LastOrderAsync(turn.Conversation.Id, ct) is not { } last)
        {
            return Failed(NoOrder);
        }

        Result<CancelOrderResponse> cancelled = await cancelOrder.Handle(last.Id, ct);
        return cancelled.IsSuccess ? new ToolOutcome($"Pedido #{ShortId(last.Id)} cancelado.") : Failed(cancelled.Error);
    }

    /// <summary>Errors of the order contract in the given properties, or in any of them if none is given.</summary>
    private Error? FindErrors(OrderDraft draft, params string[] properties)
    {
        ValidationFailure[] failures =
        [
            .. orderValidator.Validate(ToRequest(draft)).Errors.Where(failure =>
                properties.Length == 0 || properties.Any(property => failure.PropertyName.StartsWith(property, StringComparison.Ordinal))),
        ];
        return failures.Length == 0 ? null : Invalid(string.Join(' ', failures.Select(failure => failure.ErrorMessage)));
    }

    private static CreateOrderRequest ToRequest(OrderDraft draft) =>
        new(
            [.. draft.Items.Select(item => new OrderItemRequest(item.OptionId, item.Quantity, item.Notes))],
            new CustomerRequest(draft.Name, draft.Phone),
            draft.Address,
            draft.Location is { } location ? new LocationRequest(location.Latitude, location.Longitude) : null,
            Confirmed: true);

    private static Error Invalid(string detail) => AgentErrors.Tool("invalid_parameters", "Invalid parameters", detail);

    private static ToolOutcome Failed(Error error) => new($"Error, no se hizo nada. {error.Code}: {error.Detail}", IsError: true);

    private static string MissingText(OrderDraft draft) => draft.Missing() is { Count: > 0 } missing ? $" Falta: {string.Join(", ", missing)}." : "";

    private static string ShortId(Guid id) => id.ToString("N")[..4].ToUpperInvariant();

    /// <summary>Null if the model omitted the argument or sent it blank.</summary>
    private static string? Text(FunctionCallContent call, string name) =>
        call.Arguments?.TryGetValue(name, out object? value) == true && Plain(value)?.Trim() is { Length: > 0 } text
            ? text
            : null;

    /// <summary>The model sometimes copies the schema and puts the value in it: {"type":"string","description":"sin cebolla"}.</summary>
    private static string? Plain(object? value) => value switch
    {
        JsonElement { ValueKind: JsonValueKind.Object } copied =>
            copied.TryGetProperty("description", out JsonElement inner) && inner.ValueKind == JsonValueKind.String ? inner.GetString() : null,
        JsonElement { ValueKind: JsonValueKind.Array } => null,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };

    private static AIFunctionDeclaration Declare(string name, string description, string schema) =>
        AIFunctionFactory.CreateDeclaration(name, description, JsonSerializer.Deserialize<JsonElement>(schema));
}
