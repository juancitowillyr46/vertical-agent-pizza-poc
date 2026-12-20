using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Features.Menu.GetMenu;
using PizzaAgent.Api.Infrastructure.Database;
using PizzaAgent.Api.Infrastructure.Models;

namespace PizzaAgent.Api.Agent;

public sealed record AgentReply(Guid ConversationId, string Text, Guid? OrderId);

/// <summary>Answers a message: the model talks and asks for functions; the code runs them and owns the order, the prices and the summary.</summary>
public sealed class AgentService(
    ConversationLocks locks,
    ConversationStore store,
    GetMenuHandler getMenu,
    DraftEvaluator evaluator,
    AgentTools tools,
    ModelClient model,
    IOptions<AgentOptions> options)
{
    private const string NotUnderstood = "Perdona, no pude completar eso. ¿Me lo dices con otras palabras?";

    private const string NotCovered = "Por ahora no llegamos a esa ubicación, así que no puedo tomar el pedido ahí. Si quieres, comparte otra.";

    public async Task<Result<AgentReply>> ReplyAsync(Guid? conversationId, string message, DraftLocation? location, CancellationToken ct)
    {
        using IDisposable? lease = conversationId is { } id ? locks.TryTake(id) : null;
        if (conversationId is not null && lease is null)
        {
            return AgentErrors.ConversationBusy;
        }

        Conversation? conversation = conversationId is { } existing ? await store.FindAsync(existing, ct) : store.Start();
        if (conversation is null)
        {
            return AgentErrors.ConversationNotFound(conversationId!.Value);
        }

        IReadOnlyList<Message> history = await store.HistoryAsync(conversation.Id, options.Value.HistoryMessages, ct);
        var menu = new MenuCatalog((await getMenu.Handle(null, ct)).Items);
        var turn = new AgentTurn(
            conversation,
            menu,
            message,
            string.Join(' ', [.. history.Where(m => m.Role == MessageRole.User).Select(m => m.Content), message]),
            history.LastOrDefault(m => m.Role == MessageRole.Assistant)?.Content);
        if (location is not null)
        {
            turn.Draft = turn.Draft with { Location = location };
        }

        await store.SaveMessageAsync(conversation, MessageRole.User, message, ct);

        Result<string> answer = await AnswerAsync(turn, history, message, ct);
        if (!answer.IsSuccess)
        {
            return answer.Error;
        }

        string reply = await WithOrderFactsAsync(turn, answer.Value, sharedLocation: location is not null, ct);
        await store.SaveMessageAsync(conversation, MessageRole.Assistant, reply, ct);
        return new AgentReply(conversation.Id, reply, (await store.LastOrderAsync(conversation.Id, ct))?.Id);
    }

    private async Task<Result<string>> AnswerAsync(AgentTurn turn, IReadOnlyList<Message> history, string message, CancellationToken ct)
    {
        if (await AnswerWithoutModelAsync(turn, message, ct) is { } direct)
        {
            return direct;
        }

        List<ChatMessage> messages =
        [
            new(ChatRole.System, SystemPrompt.Build(turn.Menu)),
            .. await PreviousAsync(turn, history, ct),
            new(ChatRole.User, SystemPrompt.WithState(message, await StateAsync(turn, ct))),
        ];
        bool somethingChanged = false;
        bool cancelled = false;
        bool corrected = false;

        // A size alone ("mediana") answers a question about the order, even if nothing is saved yet.
        bool orderTouched = !turn.Menu.IsAnySizeSaid(message) && (turn.Draft.Items.Count == 0 || !turn.Menu.IsAnyMentioned(message));
        for (int i = 0; i < options.Value.MaxIterations; i++)
        {
            Result<ChatResponse> response = await model.AskAsync(messages, AgentTools.Declarations, ct);
            if (!response.IsSuccess)
            {
                return response.Error;
            }

            FunctionCallContent[] calls = [.. response.Value.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>()];
            if (calls.Length == 0)
            {
                string text = response.Value.Text.Trim();
                bool isFalse = text.Length == 0 || await IsFalseClaimAsync(turn, text, somethingChanged, cancelled, ct);
                if (!isFalse && (orderTouched || corrected))
                {
                    return text;
                }

                if (corrected)
                {
                    break;
                }

                corrected = true;
                messages.Add(new ChatMessage(ChatRole.Assistant, text));
                messages.Add(new ChatMessage(ChatRole.User, SystemPrompt.Correction(await StateAsync(turn, ct))));
                continue;
            }

            // Only the calls: the template of qwen2.5 drops them when the message also has text.
            messages.Add(new ChatMessage(ChatRole.Assistant, [.. calls]));
            string? finalReply = null;
            foreach (FunctionCallContent call in calls)
            {
                ToolOutcome outcome = await RunAsync(call, turn, ct);
                messages.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, outcome.Text)]));
                orderTouched |= call.Name is AgentTools.SetItemName or AgentTools.ConfirmOrderName or AgentTools.CancelOrderName;
                somethingChanged |= !outcome.IsError && call.Name != AgentTools.GetOrderStatusName;
                cancelled |= !outcome.IsError && call.Name == AgentTools.CancelOrderName;
                finalReply ??= outcome.FinalReply;
            }

            if (finalReply is not null)
            {
                return finalReply;
            }
        }

        return NotUnderstood;
    }

    /// <summary>
    /// Runs the function of the messages that need no interpretation. The model often answers them without calling it.
    /// Null if the model has to answer.
    /// </summary>
    private async Task<string?> AnswerWithoutModelAsync(AgentTurn turn, string message, CancellationToken ct)
    {
        bool hasDraft = turn.Draft.Items.Count > 0;
        if (Spanish.AsksForStatus(message))
        {
            if (!hasDraft)
            {
                return (await RunAsync(new FunctionCallContent("status", AgentTools.GetOrderStatusName), turn, ct)).FinalReply;
            }

            return await store.LastOrderAsync(turn.Conversation.Id, ct) is null ? "Tu pedido aún no está confirmado." : null;
        }

        if (Spanish.IsPlainCancel(message))
        {
            ToolOutcome cancelled = await RunAsync(new FunctionCallContent("cancel", AgentTools.CancelOrderName), turn, ct);
            return cancelled.IsError ? null : "Listo, cancelé tu pedido. Si quieres pedir otra cosa, dime.";
        }

        // The summary and its question are the end of the last reply, so a plain yes can only accept them.
        return turn.Draft.ShownSummary is not null && Spanish.IsPlainYes(message)
            ? (await RunAsync(new FunctionCallContent("confirm", AgentTools.ConfirmOrderName), turn, ct)).FinalReply
            : null;
    }

    private async Task<ToolOutcome> RunAsync(FunctionCallContent call, AgentTurn turn, CancellationToken ct)
    {
        long start = Stopwatch.GetTimestamp();
        ToolOutcome outcome = await tools.RunAsync(call, turn, ct);
        await store.SaveToolCallAsync(turn.Conversation.Id, call.Name, call.Arguments, outcome, Stopwatch.GetElapsedTime(start), ct);
        return outcome;
    }

    private async Task<bool> IsFalseClaimAsync(AgentTurn turn, string text, bool somethingChanged, bool cancelled, CancellationToken ct)
    {
        LastOrder? last = turn.Draft.Items.Count == 0 ? await store.LastOrderAsync(turn.Conversation.Id, ct) : null;
        string state = await StateAsync(turn, ct);
        return ClaimCheck.IsFalse(text, somethingChanged, cancelled || last?.Status == OrderStatus.Cancelled, confirmed: last is not null)
            || text.Contains(DraftEvaluator.SummaryTitle, StringComparison.OrdinalIgnoreCase)
            || AgentTools.Declarations.Any(function => text.Contains(function.Name, StringComparison.Ordinal))
            || ClaimCheck.InventsProgress(text, state)
            || ClaimCheck.InventsAmount(text, $"{turn.Menu.ToPrompt()}\n{state}\n{(await evaluator.EvaluateAsync(turn.Draft, ct)).Summary}");
    }

    private async Task<string> StateAsync(AgentTurn turn, CancellationToken ct)
    {
        string state = (await evaluator.EvaluateAsync(turn.Draft, ct)).State;
        if (await store.LastOrderAsync(turn.Conversation.Id, ct) is not { } last)
        {
            return state;
        }

        string previous = $"El cliente ya tiene un pedido {Spanish.Status(last.Status)}, total {Spanish.Money(last.Total)}. Si pregunta cómo va, usa get_order_status.";
        return turn.Draft.Items.Count == 0 ? previous : $"{state} {previous}";
    }

    /// <summary>
    /// Adds the summary to every reply while the order is complete. If the model says it changed something and did not,
    /// the customer still reads the real order right before confirming it. The model also forgets to say that the
    /// location is not covered, so the code says it.
    /// </summary>
    private async Task<string> WithOrderFactsAsync(AgentTurn turn, string reply, bool sharedLocation, CancellationToken ct)
    {
        OrderDraft draft = turn.Draft;
        (_, string? summary, bool isOutOfCoverage) = await evaluator.EvaluateAsync(draft, ct);
        if (isOutOfCoverage && (sharedLocation || draft.Items.Count > 0) && !ClaimCheck.SaysNotCovered(reply))
        {
            return $"{reply}\n\n{NotCovered}";
        }

        if (summary is null)
        {
            return reply;
        }

        turn.Draft = draft with { ShownSummary = summary };
        return $"{reply}\n\n{summary}";
    }

    /// <summary>
    /// Earlier messages with the functions that were called between them. Without the calls, the model learns from
    /// its own replies to say that it changed the order instead of changing it.
    /// </summary>
    private async Task<IEnumerable<ChatMessage>> PreviousAsync(AgentTurn turn, IReadOnlyList<Message> history, CancellationToken ct)
    {
        if (history.Count == 0)
        {
            return [];
        }

        IReadOnlyList<ToolCall> calls = await store.ToolCallsAsync(turn.Conversation.Id, history[0].CreatedAt, ct);
        return history
            .Select(m => (m.CreatedAt, Messages: new[] { new ChatMessage(m.Role == MessageRole.Assistant ? ChatRole.Assistant : ChatRole.User, WithoutSummary(m)) }))
            .Concat(calls.Select(c => (c.CreatedAt, Messages: ToMessages(c))))
            .OrderBy(entry => entry.CreatedAt)
            .SelectMany(entry => entry.Messages);
    }

    private static ChatMessage[] ToMessages(ToolCall call)
    {
        string id = call.Id.ToString();
        return
        [
            new(ChatRole.Assistant, [new FunctionCallContent(id, call.ToolName, JsonSerializer.Deserialize<Dictionary<string, object?>>(call.Arguments))]),
            new(ChatRole.Tool, [new FunctionResultContent(id, JsonSerializer.Deserialize<string>(call.Result ?? "null"))]),
        ];
    }

    /// <summary>The model must not see the summaries: it copies them with prices of its own.</summary>
    private static string WithoutSummary(Message message) =>
        message.Role == MessageRole.Assistant && message.Content.IndexOf(DraftEvaluator.SummaryTitle, StringComparison.Ordinal) is > 0 and int start
            ? message.Content[..start].TrimEnd()
            : message.Content;
}
