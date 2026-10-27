using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages", table =>
            table.HasCheckConstraint("ck_inbox_status", "status IN ('PENDING', 'PROCESSED', 'FAILED')"));
        builder.HasKey(x => x.EventId);
        builder.Property(x => x.EventId).ValueGeneratedNever();
        builder.Property(x => x.EventId).HasColumnName("event_id").HasColumnType("uuid");
        builder.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(150).IsRequired();
        builder.Property(x => x.ProducerService).HasColumnName("producer_service").HasMaxLength(100).IsRequired();
        builder.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasMaxLength(100);
        builder.Property(x => x.AggregateId).HasColumnName("aggregate_id").HasColumnType("uuid");
        builder.Property(x => x.PayloadVersion).HasColumnName("payload_version").HasColumnType("integer");
        builder.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ReceivedAt).HasColumnName("received_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.Status).HasConversion<string>().HasColumnName("status").HasMaxLength(20).IsRequired();
        builder.Property(x => x.RetryCount).HasColumnName("retry_count").HasColumnType("integer").HasDefaultValue(0);
        builder.Property(x => x.LastError).HasColumnName("last_error").HasColumnType("text");
        builder.HasIndex(x => new { x.Status, x.ReceivedAt })
            .HasDatabaseName("ix_inbox_messages_status_received_at");
    }
}
