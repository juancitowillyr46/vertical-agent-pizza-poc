using System.ComponentModel.DataAnnotations;

namespace PizzaAgent.Api.Infrastructure.Models;

public sealed class ModelOptions
{
    public const string Section = "Model";

    [Required]
    public Uri? Endpoint { get; set; }

    [Required]
    public string Name { get; set; } = "";

    /// <summary>Limit of one call to the model. On a CPU the first one includes loading the model.</summary>
    [Range(1, 3600)]
    public int TimeoutSeconds { get; set; } = 300;

    /// <summary>Sent on every call: the default of Ollama silently cuts longer conversations.</summary>
    [Range(2048, 131072)]
    public int ContextTokens { get; set; } = 8192;

    [Range(50, 4096)]
    public int MaxOutputTokens { get; set; } = 300;

    [Range(0.0, 2.0)]
    public float Temperature { get; set; }

    [Required]
    public string KeepAlive { get; set; } = "30m";
}
