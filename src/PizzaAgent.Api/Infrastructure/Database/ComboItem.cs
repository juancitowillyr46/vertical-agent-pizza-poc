using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

public sealed class ComboItem
{
    public Guid Id { get; set; }
    public Guid ComboProductId { get; set; }
    public Guid OptionId { get; set; }
    public ProductOption Option { get; set; } = null!;
    public int Quantity { get; set; }
}

public sealed class ComboItemConfiguration : IEntityTypeConfiguration<ComboItem>
{
    public void Configure(EntityTypeBuilder<ComboItem> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("combo_items", t => t.HasCheckConstraint("ck_combo_items_quantity", "quantity > 0"));
        builder.Property(x => x.Id).HasGeneratedId();
        builder.HasIndex(x => new { x.ComboProductId, x.OptionId }).IsUnique();
        builder.HasOne<Product>().WithMany(x => x.ComboItems).HasForeignKey(x => x.ComboProductId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(x => x.Option).WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.NoAction);
    }
}
