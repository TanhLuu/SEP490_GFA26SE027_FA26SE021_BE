using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_message", table =>
        {
            table.HasCheckConstraint("ck_inbox_message_status", "status IN ('PENDING', 'PROCESSED', 'FAILED')");
            table.HasCheckConstraint("ck_inbox_message_structure_1", "payload_version >= 1");
            table.HasCheckConstraint("ck_inbox_message_structure_2", "retry_count >= 0");
        });
        builder.HasKey(x => x.EventId).HasName("pk_inbox_message");
        builder.Property(x => x.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.EventType).HasColumnName("event_type").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(x => x.ProducerService).HasColumnName("producer_service").HasColumnType("character varying(100)").HasMaxLength(100).IsRequired();
        builder.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasColumnType("character varying(100)").HasMaxLength(100);
        builder.Property(x => x.AggregateId).HasColumnName("aggregate_id").HasColumnType("uuid");
        builder.Property(x => x.PayloadVersion).HasColumnName("payload_version").HasColumnType("integer").IsRequired();
        builder.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.ReceivedAt).HasColumnName("received_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.RetryCount).HasColumnName("retry_count").HasColumnType("integer").IsRequired().HasDefaultValue(0);
        builder.Property(x => x.LastError).HasColumnName("last_error").HasColumnType("text");
        builder.HasIndex(x => new { x.Status, x.ReceivedAt }).HasDatabaseName("ix_inbox_message_status_received_at");
        // Provisioning reads the processed commands of one type about one company, tenant or account.
        builder.HasIndex(x => new { x.EventType, x.AggregateId }).HasFilter("status = 'PROCESSED'")
            .HasDatabaseName("ix_inbox_message_processed_type_aggregate");
    }
}
