using FluentValidation;

namespace PizzaAgent.Api.Infrastructure.Http;

internal static class ValidationFilter
{
    /// <summary>Runs the slice's <see cref="IValidator{T}"/> before the handler and answers 400 <c>invalid_parameters</c> with <c>errors</c> per field.</summary>
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
        where TRequest : class =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            TRequest? request = context.Arguments.OfType<TRequest>().FirstOrDefault();
            if (request is null)
            {
                return ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["The request body is required."] });
            }

            var validator = context.HttpContext.RequestServices.GetRequiredService<IValidator<TRequest>>();
            var validation = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
            if (validation.IsValid)
            {
                return await next(context);
            }

            return ValidationProblem(validation.Errors
                .GroupBy(failure => ToCamelPath(failure.PropertyName), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Select(f => f.ErrorMessage).ToArray(), StringComparer.Ordinal));
        });

    private static ProblemResult ValidationProblem(IReadOnlyDictionary<string, string[]> errors) =>
        new(StatusCodes.Status400BadRequest, ErrorCodes.InvalidParameters, "One or more validation errors occurred.", "One or more fields are not valid. See 'errors'.", errors);

    private static string ToCamelPath(string path) =>
        string.Join('.', path.Split('.').Select(segment => segment.Length == 0 ? segment : char.ToLowerInvariant(segment[0]) + segment[1..]));
}
