using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

public enum ProductKind { Item, Combo }

public sealed class Product
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public ProductKind Kind { get; set; }
    public bool IsActive { get; set; } = true;
    public List<ProductOption> Options { get; } = [];

    /// <summary>Components; empty unless the product is a combo.</summary>
    public List<ComboItem> ComboItems { get; } = [];
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("products", t => t.HasCheckConstraint("ck_products_kind", SnakeCaseEnum.InList<ProductKind>("kind")));
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.Kind).HasDefaultValue(ProductKind.Item);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}
