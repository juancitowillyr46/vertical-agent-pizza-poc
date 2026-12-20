using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

public enum ConversationStatus { Active, Expired, Closed }

public sealed class Conversation
{
    public Guid Id { get; set; }
    public ConversationStatus Status { get; set; }

    /// <summary>Order being built, as JSON.</summary>
    public string Draft { get; set; } = "{}";

    public DateTime LastActivityAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("conversations", t => t.HasCheckConstraint("ck_conversations_status", SnakeCaseEnum.InList<ConversationStatus>("status")));
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.Status).HasDefaultValue(ConversationStatus.Active);
        builder.Property(x => x.Draft).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
        builder.Property(x => x.LastActivityAt).DefaultsToNow();
        builder.Property(x => x.CreatedAt).DefaultsToNow();
    }
}
