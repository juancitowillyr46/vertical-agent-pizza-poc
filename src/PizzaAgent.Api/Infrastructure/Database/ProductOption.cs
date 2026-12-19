using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

/// <summary>Variant of a product the customer can buy (size or presentation).</summary>
public sealed class ProductOption
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string Label { get; set; } = "";
    public int Price { get; set; }
    public bool IsAvailable { get; set; } = true;
}

public sealed class ProductOptionConfiguration : IEntityTypeConfiguration<ProductOption>
{
    public void Configure(EntityTypeBuilder<ProductOption> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("product_options", t => t.HasCheckConstraint("ck_product_options_price", "price >= 0"));
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.IsAvailable).HasDefaultValue(true);
        builder.HasIndex(x => new { x.ProductId, x.Label }).IsUnique();
        builder.HasOne(x => x.Product).WithMany(x => x.Options).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.NoAction);
    }
}
