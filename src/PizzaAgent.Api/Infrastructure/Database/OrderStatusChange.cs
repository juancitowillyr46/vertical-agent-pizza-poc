using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Database;

public sealed class OrderStatusChange
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public required OrderStatus Status { get; init; }
    public required DateTime ChangedAt { get; init; }
}

public sealed class OrderStatusChangeConfiguration : IEntityTypeConfiguration<OrderStatusChange>
{
    public void Configure(EntityTypeBuilder<OrderStatusChange> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("order_status_history");
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.ChangedAt).DefaultsToNow();
        builder.HasIndex(x => new { x.OrderId, x.ChangedAt }).HasDatabaseName("ix_status_history_order");
        builder.HasOne<Order>().WithMany(x => x.StatusHistory).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}
