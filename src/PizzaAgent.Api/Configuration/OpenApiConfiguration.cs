using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace PizzaAgent.Api.Configuration;

/// <summary>Error body (Problem Details, RFC 9457) as documented by the contract.</summary>
/// <param name="Type">Error type URI.</param>
/// <param name="Title">Short title.</param>
/// <param name="Status">HTTP status code.</param>
/// <param name="Detail">What happened and how to correct the request.</param>
/// <param name="Instance">Request path.</param>
/// <param name="Code">Stable error code in snake_case.</param>
/// <param name="TraceId">Identifier to find the request in the logs.</param>
/// <param name="Errors">Validation errors by field (camelCase path), only in validation errors.</param>
public sealed record ApiProblem(
    string Type,
    string Title,
    int Status,
    string Detail,
    string? Instance,
    string Code,
    string TraceId,
    IReadOnlyDictionary<string, string[]>? Errors = null);

internal static class OpenApiConfiguration
{
    public static IServiceCollection AddApiDocumentation(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Pizza Agent API";
                document.Info.Description = "Functions of the pizza ordering agent. Money is expressed in whole Colombian pesos (COP).";
                return Task.CompletedTask;
            });
            options.AddOperationTransformer<ApiProblemTransformer>();
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Components?.Schemas?.Remove("ProblemDetails");
                return Task.CompletedTask;
            });
        });

    public static IEndpointRouteBuilder MapApiDocumentation(this IEndpointRouteBuilder app)
    {
        if (app.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        return app;
    }
}

/// <summary>Documents the error body the API really sends, with <c>code</c> and <c>errors</c>.</summary>
internal sealed class ApiProblemTransformer : IOpenApiOperationTransformer
{
    private const string ProblemContentType = "application/problem+json";
    private const string ProblemSchemaName = "ApiProblem";

    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        IOpenApiSchema schema = await ProblemSchemaAsync(context, cancellationToken);
        operation.Responses ??= [];
        operation.Responses["500"] = new OpenApiResponse
        {
            Description = "Internal error",
            Content = new Dictionary<string, OpenApiMediaType> { [ProblemContentType] = new OpenApiMediaType() },
        };

        foreach (IOpenApiResponse response in operation.Responses.Values)
        {
            if (response.Content?.TryGetValue(ProblemContentType, out OpenApiMediaType? media) == true)
            {
                media.Schema = schema;
            }
        }
    }

    private static async Task<IOpenApiSchema> ProblemSchemaAsync(OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        OpenApiDocument document = context.Document!;
        document.Components ??= new OpenApiComponents();
        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        if (!document.Components.Schemas.ContainsKey(ProblemSchemaName))
        {
            document.Components.Schemas[ProblemSchemaName] =
                await context.GetOrCreateSchemaAsync(typeof(ApiProblem), cancellationToken: cancellationToken);
        }

        return new OpenApiSchemaReference(ProblemSchemaName, document);
    }
}
