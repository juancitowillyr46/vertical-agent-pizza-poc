using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

/// <summary>Line of an order. Names, price and contents are copies, so menu changes never alter past orders.</summary>
public sealed class OrderItem
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public required Guid OptionId { get; init; }
    public required string ProductName { get; init; }
    public required string OptionLabel { get; init; }
    public required int Quantity { get; init; }
    public required int UnitPrice { get; init; }
    public string? Notes { get; init; }

    /// <summary>Combo components as a JSON array of <c>{ name, quantity }</c>; null if the line is not a combo.</summary>
    public string? Contents { get; init; }
}

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("order_items", t =>
        {
            t.HasCheckConstraint("ck_order_items_quantity", "quantity > 0");
            t.HasCheckConstraint("ck_order_items_unit_price", "unit_price >= 0");
        });
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.Contents).HasColumnType("jsonb");
        builder.HasIndex(x => x.OrderId).HasDatabaseName("ix_order_items_order");
        builder.HasOne<Order>().WithMany(x => x.Items).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ProductOption>().WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.NoAction);
    }
}
