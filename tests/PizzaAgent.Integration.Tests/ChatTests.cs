using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class ChatTests
{
    private static readonly object Nothing = new { };
    private static readonly (string, object) Pepperoni = ("set_item", new { product = "Pepperoni Pizza", size = "Large", quantity = 1, notes = "sin cebolla" });
    private static readonly (string, object) Customer = ("set_customer", new { name = "Carlos", phone = "300 123 4567", address = "Calle 10 # 5-20" });

    private readonly ApiFixture _api;

    public ChatTests(ApiFixture api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
        api.Model.Reset();
    }

    [Fact]
    public async Task Takes_a_whole_order_and_creates_it_only_once()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Calls(("confirm_order", Nothing));
        JsonElement confirmed = await SendAsync(id, "hágale pues");

        string orderId = confirmed.Text("orderId")!;
        Assert.Contains("quedó confirmado. Total: $42.000", confirmed.Text("reply"), StringComparison.Ordinal);
        Assert.Equal("Carlos|3001234567|42000|confirmed|sin cebolla", await _api.ScalarAsync<string>($"""
            select concat_ws('|', customer_name, customer_phone, total, status, i.notes)
            from orders o join order_items i on i.order_id = o.id where o.id = '{orderId}' and conversation_id = '{id}'
            """));

        _api.Model.Calls(("confirm_order", Nothing)).Says("Tu pedido ya está confirmado.");
        Assert.Equal(orderId, (await SendAsync(id, "sí")).Text("orderId"));
        Assert.Equal(1, await CountOrdersAsync(id));
    }

    [Fact]
    public async Task Shows_the_summary_written_by_the_code_when_the_order_is_complete()
    {
        _api.Model.Calls(Pepperoni, Customer).Says("Perfecto.");

        JsonElement reply = await SendAsync(null, "Una pepperoni grande sin cebolla. Soy Carlos, 300 123 4567, Calle 10 # 5-20", SeedData.Pereira);

        Assert.Equal(
            """
            Perfecto.

            Resumen de tu pedido:
            - 1 x Pepperoni Pizza - Large (sin cebolla): $38.000
            Subtotal: $38.000
            Domicilio desde Centro: $4.000
            Total: $42.000
            Entrega: Carlos, 3001234567, Calle 10 # 5-20
            ¿Lo confirmas?
            """.ReplaceLineEndings("\n"),
            reply.Text("reply"));
        Assert.Equal(JsonValueKind.Null, reply.GetProperty("orderId").ValueKind);
    }

    [Fact]
    public async Task Cannot_confirm_a_summary_the_customer_has_not_seen()
    {
        _api.Model.Calls(Pepperoni, Customer, ("confirm_order", Nothing)).Says("Revisa el resumen.");

        JsonElement reply = await SendAsync(null, "Una pepperoni grande, Carlos, 3001234567, Calle 10 # 5-20", SeedData.Pereira);

        Assert.Contains("¿Lo confirmas?", reply.Text("reply"), StringComparison.Ordinal);
        Assert.Contains("confirmation_required", LastToolResult(), StringComparison.Ordinal);
        Assert.Equal(0, await CountOrdersAsync(reply.Text("conversationId")!));
    }

    [Fact]
    public async Task A_change_after_the_summary_needs_a_new_confirmation()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Calls(("set_item", new { product = "Pepperoni Pizza", quantity = 2 }), ("confirm_order", Nothing)).Says("Listo.");
        JsonElement changed = await SendAsync(id, "que sean dos, y confirma");

        Assert.Contains("- 2 x Pepperoni Pizza - Large (sin cebolla): $76.000", changed.Text("reply"), StringComparison.Ordinal);
        Assert.Equal(0, await CountOrdersAsync(id));

        _api.Model.Calls(("confirm_order", Nothing));
        Assert.Contains("$80.000", (await SendAsync(id, "ahora sí")).Text("reply"), StringComparison.Ordinal);
        Assert.Equal(1, await CountOrdersAsync(id));
    }

    [Theory]
    [InlineData("pizza hawaiana", "Large", "1", "una hawaiana grande", "product_not_found")]
    [InlineData("Pepperoni Pizza", "Large", "1", "una hawaiana grande", "product_not_requested")]
    [InlineData("BBQ Chicken Pizza", "Large", "1", "una BBQ grande", "option_unavailable")]
    [InlineData("Cola", "400 ml", "1.5", "una cola", "invalid_parameters")]
    [InlineData("Cola", "400 ml", "51", "51 colas", "invalid_parameters")]
    [InlineData("Cola", "400 ml", "0", "quita la cola", "item_not_in_order")]
    public async Task A_wrong_item_is_explained_to_the_model_and_changes_nothing(string product, string size, string quantity, string message, string code)
    {
        _api.Model.Calls(("set_item", new { product, size, quantity })).Says("No es posible.");

        string id = (await SendAsync(null, message)).Text("conversationId")!;

        Assert.Contains(code, LastToolResult(), StringComparison.Ordinal);
        Assert.Equal("set_item|t|0", await _api.ScalarAsync<string>($"""
            select concat_ws('|', t.tool_name, t.is_error, coalesce(jsonb_array_length(c.draft->'Items'), 0))
            from tool_calls t join conversations c on c.id = t.conversation_id where c.id = '{id}'
            """));
    }

    [Fact]
    public async Task Invalid_customer_data_is_not_saved()
    {
        _api.Model.Calls(("set_customer", new { name = "", phone = "llámame", address = "" })).Says("Dame un teléfono válido.");

        string id = (await SendAsync(null, "llámame")).Text("conversationId")!;

        Assert.Contains("invalid_parameters", LastToolResult(), StringComparison.Ordinal);
        Assert.Null(await _api.ScalarAsync<string>($"select draft->>'Phone' from conversations where id = '{id}'"));
    }

    [Theory]
    [InlineData("""{"type":"string","description":"sin cebolla"}""", "Guardado: 1 x Pepperoni Pizza - Large (sin cebolla).")]
    [InlineData("{}", "Guardado: 1 x Pepperoni Pizza - Large.")]
    public async Task Notes_sent_as_an_object_are_never_saved_as_code(string notes, string saved)
    {
        _api.Model.Calls(("set_item", new { product = "Pepperoni Pizza", size = "Large", quantity = 1, notes = JsonSerializer.Deserialize<JsonElement>(notes) })).Says("Listo.");

        await SendAsync(null, "una pepperoni grande sin cebolla");

        Assert.StartsWith(saved, LastToolResult(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_customer_the_model_made_up_is_not_saved()
    {
        _api.Model.Calls(("set_customer", new { name = "Juan Pérez", phone = "444-555-6666", address = "Calle Real 123" })).Says("¿Qué quieres pedir?");

        string id = (await SendAsync(null, "Hola, quiero lo de siempre")).Text("conversationId")!;

        Assert.Contains("data_not_given", LastToolResult(), StringComparison.Ordinal);
        Assert.Null(await _api.ScalarAsync<string>($"select draft->>'Name' from conversations where id = '{id}'"));
    }

    [Fact]
    public async Task A_size_nobody_said_is_asked_and_its_answer_is_saved()
    {
        _api.Model.Calls(("set_item", new { product = "Margherita Pizza", size = "Large", quantity = 1 })).Says("¿Mediana o grande?");
        string id = (await SendAsync(null, "Una margarita")).Text("conversationId")!;
        Assert.Contains("size_required", LastToolResult(), StringComparison.Ordinal);

        _api.Model.Says("Una margarita mediana, ¿y tu dirección?")
            .Calls(("set_item", new { product = "Margherita Pizza", size = "Medium", quantity = 1 })).Says("¿Cuál es tu dirección?");
        await SendAsync(id, "Mediana");

        Assert.Contains("Margherita Pizza - Medium", LastToolResult(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Cambia la pepperoni por un agua", "Water", null, "- 1 x Water - 600 ml: $4.000")]
    [InlineData("La pizza mejor mediana", "Pepperoni Pizza", "Medium", "- 1 x Pepperoni Pizza - Medium (sin cebolla): $28.000")]
    public async Task A_swap_takes_out_the_old_product(string message, string product, string? size, string line)
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Calls(("set_item", new { product, size, quantity = 1 }), ("set_item", new { product = "Pepperoni Pizza", size = "Large", quantity = 0 })).Says("Listo.");
        JsonElement reply = await SendAsync(id, message);

        Assert.Contains($"Resumen de tu pedido:\n{line}\nSubtotal", reply.Text("reply"), StringComparison.Ordinal);
        Assert.DoesNotContain("Error", LastToolResult(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_code_says_that_the_location_is_not_covered_if_the_model_does_not()
    {
        _api.Model.Calls(Pepperoni).Says("Ya tengo tu pedido.").Says("Entendido, confirmamos tu pedido.").Says("Dame otra ubicación.");

        JsonElement reply = await SendAsync(null, "Una pepperoni grande", SeedData.Bogota);
        Assert.StartsWith("Ya tengo tu pedido.\n\nPor ahora no llegamos a esa ubicación", reply.Text("reply"), StringComparison.Ordinal);

        Assert.StartsWith("Dame otra ubicación.\n\nPor ahora no llegamos", (await SendAsync(reply.Text("conversationId"), "Sí, confirmo")).Text("reply"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tells_the_model_when_the_location_is_not_covered()
    {
        _api.Model.Says("No llegamos a tu zona.");

        JsonElement reply = await SendAsync(null, "Esta es mi ubicación.", SeedData.Bogota);

        Assert.Equal("No llegamos a tu zona.", reply.Text("reply"));
        Assert.Contains("fuera de cobertura", _api.Model.Requests[0][^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_false_claim_is_corrected_before_the_customer_reads_it()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Says("Ya he confirmado tu pedido.").Calls(("confirm_order", Nothing));
        JsonElement reply = await SendAsync(id, "hágale pues");

        Assert.Contains("quedó confirmado", reply.Text("reply"), StringComparison.Ordinal);
        Assert.Equal(1, await CountOrdersAsync(id));
    }

    [Fact]
    public async Task A_repeated_false_claim_never_reaches_the_customer()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Says("Ya he confirmado tu pedido.").Says("Tu pedido ha sido cancelado.");
        JsonElement reply = await SendAsync(id, "hágale pues");

        Assert.StartsWith("Perdona, no pude completar eso.", reply.Text("reply"), StringComparison.Ordinal);
        Assert.Equal(0, await CountOrdersAsync(id));
    }

    [Fact]
    public async Task The_model_neither_sees_nor_writes_summaries()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Says("Resumen de tu pedido:\n- 2 x Pepperoni Pizza - Large\n¿Lo confirmas?").Says("El total es $81.000.");
        JsonElement reply = await SendAsync(id, "mejor dos");

        Assert.StartsWith("Perdona, no pude completar eso.", reply.Text("reply"), StringComparison.Ordinal);
        IReadOnlyList<ChatMessage> seen = _api.Model.Requests[^2];
        Assert.Equal("Perfecto.", seen[^2].Text);
        Assert.Contains("Total con domicilio: $42.000.", seen[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Repeats_the_real_summary_when_the_model_changed_nothing()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Says("Entendido, son dos pizzas.");
        JsonElement reply = await SendAsync(id, "mejor dos");

        Assert.Contains("- 1 x Pepperoni Pizza - Large (sin cebolla): $38.000", reply.Text("reply"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tells_the_model_about_the_confirmed_order()
    {
        string id = await StartCompleteOrderAsync();
        _api.Model.Says("Con gusto.");
        await SendAsync(id, "sí");

        await SendAsync(id, "gracias");

        Assert.Contains("[Estado del pedido: El cliente ya tiene un pedido confirmado, total $42.000.", _api.Model.Requests[^1][^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_plain_yes_confirms_without_the_model()
    {
        string id = await StartCompleteOrderAsync();
        int requests = _api.Model.Requests.Count;

        Assert.StartsWith("Tu pedido aún no está confirmado.", (await SendAsync(id, "¿cómo va?")).Text("reply"), StringComparison.Ordinal);
        Assert.Contains("quedó confirmado. Total: $42.000", (await SendAsync(id, "Sí, confirmo")).Text("reply"), StringComparison.Ordinal);

        Assert.Equal(requests, _api.Model.Requests.Count);
        Assert.Equal(1, await CountOrdersAsync(id));
    }

    [Fact]
    public async Task A_plain_cancellation_empties_the_draft_without_the_model()
    {
        string id = await StartCompleteOrderAsync();
        int requests = _api.Model.Requests.Count;

        JsonElement reply = await SendAsync(id, "Ya no quiero nada, cancela el pedido");

        Assert.Equal("Listo, cancelé tu pedido. Si quieres pedir otra cosa, dime.", reply.Text("reply"));
        Assert.Equal(requests, _api.Model.Requests.Count);
        Assert.Equal("[]", await _api.ScalarAsync<string>($"select (draft->'Items')::text from conversations where id = '{id}'"));
    }

    [Fact]
    public async Task The_model_explains_when_there_is_nothing_to_cancel()
    {
        _api.Model.Says("No tienes ningún pedido.");

        Assert.Equal("No tienes ningún pedido.", (await SendAsync(null, "cancela")).Text("reply"));
    }

    [Fact]
    public async Task The_model_can_repeat_the_real_amounts_but_not_invent_the_progress()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Says("Son $38.000 más $4.000 de domicilio: $42.000.").Says("Tu pedido va en camino.").Says("Usa confirm_order.");

        Assert.StartsWith("Son $38.000", (await SendAsync(id, "¿cuánto es?")).Text("reply"), StringComparison.Ordinal);
        Assert.StartsWith("Perdona, no pude completar eso.", (await SendAsync(id, "¿llega pronto?")).Text("reply"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_code_answers_how_the_order_is_going()
    {
        string id = await StartCompleteOrderAsync();
        await SendAsync(id, "sí");
        int requests = _api.Model.Requests.Count;

        JsonElement reply = await SendAsync(id, "¿Cómo va mi pedido?");

        Assert.EndsWith("está confirmado.", reply.Text("reply"), StringComparison.Ordinal);
        Assert.Equal(requests, _api.Model.Requests.Count);
    }

    [Fact]
    public async Task A_change_the_model_ignored_is_asked_again()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Says("Claro, dos de pepperoni.").Calls(("set_item", new { product = "Pepperoni Pizza", quantity = 2 })).Says("Listo.");
        JsonElement reply = await SendAsync(id, "mejor dos pepperoni");

        Assert.Contains("- 2 x Pepperoni Pizza - Large (sin cebolla): $76.000", reply.Text("reply"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_model_sees_the_functions_it_called_before()
    {
        string id = await StartCompleteOrderAsync();

        _api.Model.Says("Con gusto.");
        await SendAsync(id, "gracias");

        Assert.Equal(
            ["set_item", "set_customer"],
            _api.Model.Requests[^1].SelectMany(m => m.Contents).OfType<FunctionCallContent>().Select(c => c.Name));
    }

    [Fact]
    public async Task A_shared_location_is_not_an_address()
    {
        _api.Model.Calls(("set_customer", new { address = "Esta es mi ubicación" })).Says("¿Cuál es tu dirección?");

        string id = (await SendAsync(null, "Esta es mi ubicación.", SeedData.Pereira)).Text("conversationId")!;

        Assert.Null(await _api.ScalarAsync<string>($"select draft->>'Address' from conversations where id = '{id}'"));
    }

    [Fact]
    public async Task Stops_when_the_model_only_asks_for_functions()
    {
        for (int i = 0; i < 5; i++)
        {
            _api.Model.Calls(("get_order_status", Nothing));
        }

        JsonElement reply = await SendAsync(null, "¿cómo va?");

        Assert.StartsWith("Perdona, no pude completar eso.", reply.Text("reply"), StringComparison.Ordinal);
        Assert.Equal(5, _api.Model.Requests.Count);
    }

    [Fact]
    public async Task Cancels_the_draft_first_and_the_confirmed_order_after()
    {
        string id = await StartCompleteOrderAsync();
        _api.Model.Calls(("cancel_order", Nothing)).Says("Tu pedido ha sido cancelado.");
        Assert.Equal("Tu pedido ha sido cancelado.", (await SendAsync(id, "me arrepentí, cancela")).Text("reply"));

        _api.Model.Calls(Pepperoni).Says("Listo.");
        await SendAsync(id, "otra vez la pepperoni grande");
        string orderId = (await SendAsync(id, "sí")).Text("orderId")!;
        Assert.StartsWith("Listo, cancelé tu pedido.", (await SendAsync(id, "cancela")).Text("reply"), StringComparison.Ordinal);
        Assert.Contains("está cancelado", (await SendAsync(id, "¿cómo va?")).Text("reply"), StringComparison.Ordinal);
        Assert.Equal("cancelled", await _api.ScalarAsync<string>($"select status from orders where id = '{orderId}'"));
    }

    [Fact]
    public async Task Remembers_the_conversation()
    {
        _api.Model.Says("¡Hola!").Says("Dime.");
        string id = (await SendAsync(null, "hola")).Text("conversationId")!;

        await SendAsync(id, "quiero pedir");

        Assert.Equal(["hola", "¡Hola!"], _api.Model.Requests[1].Skip(1).SkipLast(1).Select(m => m.Text));
        Assert.Equal("user,assistant,user,assistant", await _api.ScalarAsync<string>(
            $"select string_agg(role, ',' order by created_at) from messages where conversation_id = '{id}'"));
    }

    [Fact]
    public async Task Answers_one_message_at_a_time()
    {
        _api.Model.Says("¡Hola!");
        string id = (await SendAsync(null, "hola")).Text("conversationId")!;
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        _api.Model.Does(async _ =>
        {
            started.SetResult();
            await release.Task;
            return new ChatMessage(ChatRole.Assistant, "Listo.");
        });

        Task<JsonElement> first = SendAsync(id, "uno");
        await started.Task;
        await PostAsync(id, "dos").ShouldFailAsync(HttpStatusCode.Conflict, "conversation_busy");
        release.SetResult();

        Assert.Equal("Listo.", (await first).Text("reply"));
    }

    [Fact]
    public async Task A_model_that_fails_is_reported()
    {
        _api.Model.Does(_ => throw new HttpRequestException("refused"));
        await PostAsync(null, "hola").ShouldFailAsync(HttpStatusCode.ServiceUnavailable, "model_unavailable");

        _api.Model.Does(async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new ChatMessage();
        });
        await PostAsync(null, "hola").ShouldFailAsync(HttpStatusCode.GatewayTimeout, "model_timeout");
    }

    [Fact]
    public async Task Invalid_requests_never_reach_the_model()
    {
        await PostAsync(SeedData.Unknown, "hola").ShouldFailAsync(HttpStatusCode.NotFound, "conversation_not_found");
        Assert.Equal(["message"], (await PostAsync(null, " ").ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters")).ErrorFields());
        Assert.Equal(
            ["location.longitude"],
            (await PostAsync(null, "hola", new { latitude = 4.81 }).ShouldFailAsync(HttpStatusCode.BadRequest, "invalid_parameters")).ErrorFields());
        Assert.Empty(_api.Model.Requests);
    }

    private async Task<string> StartCompleteOrderAsync()
    {
        _api.Model.Calls(Pepperoni, Customer).Says("Perfecto.");
        return (await SendAsync(null, "Una pepperoni grande sin cebolla. Soy Carlos, 300 123 4567, Calle 10 # 5-20", SeedData.Pereira)).Text("conversationId")!;
    }

    private Task<JsonElement> SendAsync(string? conversationId, string message, object? location = null) =>
        PostAsync(conversationId, message, location).ShouldBeAsync(HttpStatusCode.OK);

    private Task<HttpResponseMessage> PostAsync(string? conversationId, string message, object? location = null) =>
        _api.Client.PostAsJsonAsync("/chat", new { conversationId, message, location });

    private string LastToolResult() =>
        _api.Model.Requests[^1].SelectMany(m => m.Contents).OfType<FunctionResultContent>().Last().Result!.ToString()!;

    private Task<long> CountOrdersAsync(string conversationId) =>
        _api.ScalarAsync<long>($"select count(*) from orders where conversation_id = '{conversationId}'");
}
