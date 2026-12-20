using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PizzaAgent.Api.Configuration;
using PizzaAgent.Api.Infrastructure.Database;
using Testcontainers.PostgreSql;

namespace PizzaAgent.Integration.Tests;

/// <summary>The real API on a PostgreSQL container with the migrations and the same seed Compose loads. Started once per run.</summary>
public sealed class ApiFixture : IAsyncLifetime, IDisposable
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;

    public HttpClient Client => _client ?? throw new InvalidOperationException("The fixture is not initialized.");

    public ScriptedChatClient Model { get; } = new();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>();
        options.UseAppDatabase(_container.GetConnectionString());
        await using (var db = new AppDbContext(options.Options))
        {
            await db.Database.MigrateAsync();
        }

        await ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "seed.sql")));
        _factory = new ApiFactory(_container.GetConnectionString(), Model);
        _client = _factory.CreateClient();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
        Model.Dispose();
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var dataSource = NpgsqlDataSource.Create(_container.GetConnectionString());
        await using NpgsqlCommand command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<T?> ScalarAsync<T>(string sql)
    {
        await using var dataSource = NpgsqlDataSource.Create(_container.GetConnectionString());
        await using NpgsqlCommand command = dataSource.CreateCommand(sql);
        object? value = await command.ExecuteScalarAsync();
        return value is null or DBNull ? default : (T)value;
    }

    private sealed class ApiFactory(string connectionString, IChatClient model) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting("ConnectionStrings:Default", connectionString)
                .UseSetting("Model:TimeoutSeconds", "2")
                .ConfigureTestServices(services => services.AddSingleton(model));
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTests : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
