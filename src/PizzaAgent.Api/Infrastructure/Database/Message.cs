using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

public enum MessageRole { System, User, Assistant, Tool }

public sealed class Message
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public MessageRole Role { get; set; }
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("messages", t => t.HasCheckConstraint("ck_messages_role", SnakeCaseEnum.InList<MessageRole>("role")));
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.CreatedAt).DefaultsToNow();
        builder.HasIndex(x => new { x.ConversationId, x.CreatedAt }).HasDatabaseName("ix_messages_conversation");
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.NoAction);
    }
}
