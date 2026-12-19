namespace PizzaAgent.Api.Infrastructure.Http;

/// <summary>Codes of the errors that do not belong to a business rule.</summary>
internal static class ErrorCodes
{
    public const string InvalidParameters = "invalid_parameters";
    public const string ResourceNotFound = "resource_not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string InternalError = "internal_error";
}
