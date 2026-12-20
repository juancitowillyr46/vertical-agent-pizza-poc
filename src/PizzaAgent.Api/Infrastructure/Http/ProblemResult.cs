using Microsoft.AspNetCore.Mvc;

namespace PizzaAgent.Api.Infrastructure.Http;

/// <summary>Problem Details response; written with <see cref="IProblemDetailsService"/> so it adds <c>type</c> and <c>instance</c>.</summary>
internal sealed class ProblemResult(int status, string code, string title, string detail, IReadOnlyDictionary<string, string[]>? errors = null) : IResult
{
    public async Task ExecuteAsync(HttpContext httpContext)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        problem.Extensions["code"] = code;
        if (errors is not null)
        {
            problem.Extensions["errors"] = errors;
        }

        httpContext.Response.StatusCode = status;
        var service = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await service.WriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}
