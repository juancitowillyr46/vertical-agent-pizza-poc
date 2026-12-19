using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Database;

public sealed class Order
{
    public Guid Id { get; private set; }
    public Guid? ConversationId { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerPhone { get; init; }
    public required string Address { get; init; }
    public required Guid RestaurantId { get; init; }
    public required double DeliveryLatitude { get; init; }
    public required double DeliveryLongitude { get; init; }
    public required decimal DistanceKm { get; init; }
    public OrderStatus Status { get; private set; }
    public required int Subtotal { get; init; }
    public required int DeliveryFee { get; init; }
    public required int Total { get; init; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public List<OrderItem> Items { get; init; } = [];
    public List<OrderStatusChange> StatusHistory { get; } = [];

    public void Confirm(DateTime now)
    {
        CreatedAt = now;
        SetStatus(OrderStatus.Confirmed, now);
    }

    /// <summary>Moves the order to <paramref name="next"/> and records it, unless the state machine forbids it.</summary>
    public bool TryMoveTo(OrderStatus next, DateTime now)
    {
        if (!OrderStatusTransitions.IsAllowed(Status, next))
        {
            return false;
        }

        SetStatus(next, now);
        return true;
    }

    private void SetStatus(OrderStatus status, DateTime now)
    {
        Status = status;
        UpdatedAt = now;
        StatusHistory.Add(new OrderStatusChange { Status = status, ChangedAt = now });
    }
}

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("orders", t =>
        {
            t.HasCheckConstraint("ck_orders_status", SnakeCaseEnum.InList<OrderStatus>("status"));
            t.HasCheckConstraint("ck_orders_subtotal", "subtotal >= 0");
            t.HasCheckConstraint("ck_orders_delivery_fee", "delivery_fee >= 0");
            t.HasCheckConstraint("ck_orders_total", "total >= 0");
        });
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.DistanceKm).HasPrecision(6, 2);
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.Property(x => x.CreatedAt).DefaultsToNow();
        builder.Property(x => x.UpdatedAt).DefaultsToNow();
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_orders_status");
        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("ix_orders_created_at");
        builder.HasOne<Restaurant>().WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.NoAction);
    }
}
