using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages");
        builder.HasKey(message => message.EventId);
        builder.Property(message => message.EventId)
            .HasColumnName("event_id")
            .ValueGeneratedNever();
        builder.Property(message => message.EventType)
            .HasColumnName("event_type")
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(message => message.ProducerService)
            .HasColumnName("producer_service")
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(message => message.AggregateType)
            .HasColumnName("aggregate_type")
            .HasMaxLength(100);
        builder.Property(message => message.AggregateId)
            .HasColumnName("aggregate_id");
        builder.Property(message => message.PayloadVersion)
            .HasColumnName("payload_version")
            .IsRequired();
        builder.Property(message => message.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Property(message => message.OccurredAt)
            .HasColumnName("occurred_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(message => message.ReceivedAt)
            .HasColumnName("received_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(message => message.ProcessedAt)
            .HasColumnName("processed_at")
            .HasColumnType("timestamp with time zone");
        builder.Property(message => message.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(message => message.RetryCount)
            .HasColumnName("retry_count")
            .IsRequired();
        builder.Property(message => message.LastError)
            .HasColumnName("last_error")
            .HasMaxLength(2000);
        builder.HasIndex(message => new { message.Status, message.ReceivedAt })
            .HasDatabaseName("ix_inbox_messages_status_received_at");
    }
}
