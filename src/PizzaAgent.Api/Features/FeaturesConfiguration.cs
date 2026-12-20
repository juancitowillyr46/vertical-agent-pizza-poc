using FluentValidation;
using PizzaAgent.Api.Features.Chat.SendMessage;
using PizzaAgent.Api.Features.Coverage.CheckDeliveryCoverage;
using PizzaAgent.Api.Features.Menu.CheckAvailability;
using PizzaAgent.Api.Features.Menu.GetMenu;
using PizzaAgent.Api.Features.Orders;
using PizzaAgent.Api.Features.Orders.CalculateTotal;
using PizzaAgent.Api.Features.Orders.CancelOrder;
using PizzaAgent.Api.Features.Orders.CreateOrder;
using PizzaAgent.Api.Features.Orders.GetOrderStatus;
using PizzaAgent.Api.Features.Orders.UpdateOrderStatus;

namespace PizzaAgent.Api.Features;

internal static class FeaturesConfiguration
{
    public static IServiceCollection AddFeatures(this IServiceCollection services) =>
        services.AddSingleton(TimeProvider.System)
            .AddValidatorsFromAssembly(typeof(FeaturesConfiguration).Assembly)
            .AddScoped<GetMenuHandler>()
            .AddScoped<CheckAvailabilityHandler>()
            .AddScoped<CheckDeliveryCoverageHandler>()
            .AddScoped<CalculateTotalHandler>()
            .AddScoped<OrderStatusWriter>()
            .AddScoped<CreateOrderHandler>()
            .AddScoped<GetOrderStatusHandler>()
            .AddScoped<CancelOrderHandler>()
            .AddScoped<UpdateOrderStatusHandler>()
            .AddScoped<SendMessageHandler>();

    public static IEndpointRouteBuilder MapFeatures(this IEndpointRouteBuilder app)
    {
        GetMenuEndpoint.Map(app);
        CheckAvailabilityEndpoint.Map(app);
        CheckDeliveryCoverageEndpoint.Map(app);
        CalculateTotalEndpoint.Map(app);
        CreateOrderEndpoint.Map(app);
        GetOrderStatusEndpoint.Map(app);
        CancelOrderEndpoint.Map(app);
        UpdateOrderStatusEndpoint.Map(app);
        SendMessageEndpoint.Map(app);
        return app;
    }
}
