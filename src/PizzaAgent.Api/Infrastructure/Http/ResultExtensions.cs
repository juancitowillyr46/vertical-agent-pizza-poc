using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Http;

internal static class ResultExtensions
{
    public static IResult ToOk<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();

    public static IResult ToCreated<T>(this Result<T> result, Func<T, string> location) =>
        result.IsSuccess ? Results.Created(location(result.Value), result.Value) : result.Error.ToProblem();

    private static ProblemResult ToProblem(this Error error) => new(error.Status, error.Code, error.Title, error.Detail);
}
