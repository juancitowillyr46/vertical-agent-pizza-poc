using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

/// <summary>Function requested by the model, with its arguments and result as JSON.</summary>
public sealed class ToolCall
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string ToolName { get; set; } = "";
    public string Arguments { get; set; } = "{}";
    public string? Result { get; set; }
    public bool IsError { get; set; }
    public int? DurationMs { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class ToolCallConfiguration : IEntityTypeConfiguration<ToolCall>
{
    public void Configure(EntityTypeBuilder<ToolCall> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("tool_calls");
        builder.Property(x => x.Id).HasGeneratedId();
        builder.Property(x => x.Arguments).HasColumnType("jsonb");
        builder.Property(x => x.Result).HasColumnType("jsonb");
        builder.Property(x => x.IsError).HasDefaultValue(false);
        builder.Property(x => x.CreatedAt).DefaultsToNow();
        builder.HasIndex(x => new { x.ConversationId, x.CreatedAt }).HasDatabaseName("ix_tool_calls_conversation");
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.NoAction);
    }
}
