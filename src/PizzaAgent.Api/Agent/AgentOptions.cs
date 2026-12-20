using System.ComponentModel.DataAnnotations;

namespace PizzaAgent.Api.Agent;

public sealed class AgentOptions
{
    public const string Section = "Agent";

    /// <summary>Calls to the model allowed to answer one message.</summary>
    [Range(1, 20)]
    public int MaxIterations { get; set; } = 5;

    /// <summary>Previous messages sent to the model.</summary>
    [Range(0, 200)]
    public int HistoryMessages { get; set; } = 20;
}
