using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Models;

internal static class ModelErrors
{
    public static readonly Error Unavailable = new(
        "model_unavailable",
        "Model unavailable",
        "The language model did not answer. Check that it is running and installed, then send the message again.",
        StatusCodes.Status503ServiceUnavailable);

    public static readonly Error Timeout = new(
        "model_timeout",
        "Model timeout",
        "The language model took too long. Send the message again or raise Model:TimeoutSeconds.",
        StatusCodes.Status504GatewayTimeout);
}
