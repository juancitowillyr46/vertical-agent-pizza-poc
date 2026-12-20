using System.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OllamaSharp;
using OllamaSharp.Models;
using OllamaSharp.Models.Exceptions;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Models;

/// <summary>Calls the configured model with its limits, and turns its failures into errors of the API.</summary>
public sealed partial class ModelClient(IChatClient client, IOptions<ModelOptions> options, ILogger<ModelClient> logger)
{
    public async Task<Result<ChatResponse>> AskAsync(IEnumerable<ChatMessage> messages, IList<AITool> tools, CancellationToken ct)
    {
        ModelOptions model = options.Value;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(model.TimeoutSeconds));
        long start = Stopwatch.GetTimestamp();
        try
        {
            ChatResponse response = await client.GetResponseAsync(messages, ToChatOptions(model, tools), limit.Token);
            TimeSpan elapsed = Stopwatch.GetElapsedTime(start);
            UsageDetails? usage = response.Usage;
            LogCall(logger, model.Name, elapsed.TotalSeconds, usage?.InputTokenCount, usage?.OutputTokenCount);
            return response;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            LogTimeout(logger, model.Name, model.TimeoutSeconds);
            return ModelErrors.Timeout;
        }
        catch (Exception exception) when (exception is HttpRequestException or OllamaException)
        {
            LogUnavailable(logger, exception, model.Name);
            return ModelErrors.Unavailable;
        }
    }

    private static ChatOptions ToChatOptions(ModelOptions model, IList<AITool> tools)
    {
        var options = new ChatOptions { Temperature = model.Temperature, MaxOutputTokens = model.MaxOutputTokens, Tools = tools };
        options.AddOllamaOption(OllamaOption.NumCtx, model.ContextTokens);
        options.AdditionalProperties!["keep_alive"] = model.KeepAlive;
        return options;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Model {Model} answered in {ElapsedSeconds:0.0} s ({InputTokens} tokens in, {OutputTokens} out)")]
    private static partial void LogCall(ILogger logger, string model, double elapsedSeconds, long? inputTokens, long? outputTokens);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Model {Model} did not answer in {TimeoutSeconds} s")]
    private static partial void LogTimeout(ILogger logger, string model, int timeoutSeconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Model {Model} is unavailable")]
    private static partial void LogUnavailable(ILogger logger, Exception exception, string model);
}
