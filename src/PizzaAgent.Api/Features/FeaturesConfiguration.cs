using FluentValidation;
using PizzaAgent.Api.Features.Coverage.CheckDeliveryCoverage;
using PizzaAgent.Api.Features.Menu.CheckAvailability;
using PizzaAgent.Api.Features.Menu.GetMenu;
using PizzaAgent.Api.Features.Orders.CalculateTotal;

namespace PizzaAgent.Api.Features;

internal static class FeaturesConfiguration
{
    public static IServiceCollection AddFeatures(this IServiceCollection services) =>
        services.AddValidatorsFromAssembly(typeof(FeaturesConfiguration).Assembly)
            .AddScoped<GetMenuHandler>()
            .AddScoped<CheckAvailabilityHandler>()
            .AddScoped<CheckDeliveryCoverageHandler>()
            .AddScoped<CalculateTotalHandler>();

    public static IEndpointRouteBuilder MapFeatures(this IEndpointRouteBuilder app)
    {
        GetMenuEndpoint.Map(app);
        CheckAvailabilityEndpoint.Map(app);
        CheckDeliveryCoverageEndpoint.Map(app);
        CalculateTotalEndpoint.Map(app);
        return app;
    }
}
