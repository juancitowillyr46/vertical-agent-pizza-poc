using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

public sealed class Restaurant
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public decimal DeliveryRadiusKm { get; set; }
    public int DeliveryFee { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("restaurants", t =>
        {
            t.HasCheckConstraint("ck_restaurants_latitude", "latitude between -90 and 90");
            t.HasCheckConstraint("ck_restaurants_longitude", "longitude between -180 and 180");
            t.HasCheckConstraint("ck_restaurants_delivery_radius_km", "delivery_radius_km > 0");
            t.HasCheckConstraint("ck_restaurants_delivery_fee", "delivery_fee >= 0");
        });
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.DeliveryRadiusKm).HasPrecision(6, 2);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}
