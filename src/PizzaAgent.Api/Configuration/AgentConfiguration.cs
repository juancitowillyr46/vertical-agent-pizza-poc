using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OllamaSharp;
using PizzaAgent.Api.Agent;
using PizzaAgent.Api.Infrastructure.Models;

namespace PizzaAgent.Api.Configuration;

internal static class AgentConfiguration
{
    private const string ModelHttpClient = "model";

    public static IServiceCollection AddAgent(this IServiceCollection services)
    {
        services.AddOptions<ModelOptions>().BindConfiguration(ModelOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<AgentOptions>().BindConfiguration(AgentOptions.Section).ValidateDataAnnotations().ValidateOnStart();

        // ModelClient sets the limit of each call; the 100 seconds of HttpClient are too short for a model on a CPU.
        services.AddHttpClient(ModelHttpClient, (provider, http) =>
        {
            http.BaseAddress = provider.GetRequiredService<IOptions<ModelOptions>>().Value.Endpoint;
            http.Timeout = Timeout.InfiniteTimeSpan;
        });
        services.AddScoped<IChatClient>(provider => new OllamaApiClient(
            provider.GetRequiredService<IHttpClientFactory>().CreateClient(ModelHttpClient),
            provider.GetRequiredService<IOptions<ModelOptions>>().Value.Name));

        return services
            .AddSingleton<ConversationLocks>()
            .AddScoped<ModelClient>()
            .AddScoped<ConversationStore>()
            .AddScoped<DraftEvaluator>()
            .AddScoped<AgentTools>()
            .AddScoped<AgentService>();
    }
}
