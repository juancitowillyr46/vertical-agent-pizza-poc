using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.Api.Configuration;

/// <summary>PostgreSQL connection. The connection string lives in User Secrets or the environment.</summary>
public static class DatabaseConfiguration
{
    private const string ConnectionStringName = "Default";

    /// <summary>Options shared by the API and whoever applies the migrations.</summary>
    public static DbContextOptionsBuilder UseAppDatabase(this DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
    }

    internal static IServiceCollection AddDatabase(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>((provider, options) =>
            options.UseAppDatabase(GetRequiredConnectionString(provider.GetRequiredService<IConfiguration>())));
        services.AddHostedService<ConnectionStringValidator>();
        return services;
    }

    private static string GetRequiredConnectionString(IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString(ConnectionStringName);
        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException(
                $"Missing ConnectionStrings:{ConnectionStringName}. Set it with User Secrets or the ConnectionStrings__{ConnectionStringName} environment variable.")
            : connectionString;
    }

    private sealed class ConnectionStringValidator(IConfiguration configuration) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            GetRequiredConnectionString(configuration);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
