using Microsoft.EntityFrameworkCore;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Database;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductOption> ProductOptions => Set<ProductOption>();

    public DbSet<Restaurant> Restaurants => Set<Restaurant>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<Message> Messages => Set<Message>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        configurationBuilder.Properties<OrderStatus>().HaveConversion<SnakeCaseEnumConverter<OrderStatus>>();
        configurationBuilder.Properties<ProductKind>().HaveConversion<SnakeCaseEnumConverter<ProductKind>>();
        configurationBuilder.Properties<ConversationStatus>().HaveConversion<SnakeCaseEnumConverter<ConversationStatus>>();
        configurationBuilder.Properties<MessageRole>().HaveConversion<SnakeCaseEnumConverter<MessageRole>>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
