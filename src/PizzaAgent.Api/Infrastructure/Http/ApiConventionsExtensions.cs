using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http.Json;

namespace PizzaAgent.Api.Infrastructure.Http;

internal static class ApiConventionsExtensions
{
    private const string BadRequestType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";

    private static readonly Dictionary<int, (string Code, string Title, string Detail)> DefaultsByStatus = new()
    {
        [StatusCodes.Status404NotFound] = (ErrorCodes.ResourceNotFound, "Not found", "The requested resource does not exist."),
        [StatusCodes.Status405MethodNotAllowed] = (ErrorCodes.MethodNotAllowed, "Method not allowed", "The HTTP method is not allowed on this route."),
    };

    public static IServiceCollection AddApiConventions(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("en");

        services.ConfigureHttpJsonOptions(ConfigureJson);
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails(options => options.CustomizeProblemDetails = Customize);
        return services;
    }

    public static IApplicationBuilder UseApiConventions(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }

    private static void ConfigureJson(JsonOptions options)
    {
        JsonSerializerOptions json = options.SerializerOptions;
        json.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        json.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
        json.NumberHandling = JsonNumberHandling.Strict;
        json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
    }

    private static void Customize(ProblemDetailsContext context)
    {
        Microsoft.AspNetCore.Mvc.ProblemDetails problem = context.ProblemDetails;
        int status = problem.Status ?? context.HttpContext.Response.StatusCode;
        problem.Status = status;
        problem.Type = status == StatusCodes.Status400BadRequest ? BadRequestType : $"https://httpstatuses.com/{status}";
        problem.Instance = context.HttpContext.Request.Path;

        if (problem.Extensions.ContainsKey("code"))
        {
            return;
        }

        if (DefaultsByStatus.TryGetValue(status, out var defaults))
        {
            (problem.Extensions["code"], problem.Title, problem.Detail) = defaults;
        }
        else
        {
            problem.Extensions["code"] = status < StatusCodes.Status500InternalServerError ? ErrorCodes.InvalidParameters : ErrorCodes.InternalError;
        }
    }
}
