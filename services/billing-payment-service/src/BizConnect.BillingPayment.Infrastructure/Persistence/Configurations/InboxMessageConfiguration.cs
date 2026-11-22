using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("InboxMessage", table =>
        {
            table.HasCheckConstraint("CK_InboxMessage_status", "\"status\" IN ('PENDING', 'PROCESSED', 'FAILED')");
        });
        builder.HasKey(entity => entity.EventId);
        builder.Property(entity => entity.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.EventType).HasColumnName("event_type").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(entity => entity.ProducerService).HasColumnName("producer_service").HasColumnType("character varying(100)").HasMaxLength(100).IsRequired();
        builder.Property(entity => entity.AggregateType).HasColumnName("aggregate_type").HasColumnType("character varying(100)").HasMaxLength(100);
        builder.Property(entity => entity.AggregateId).HasColumnName("aggregate_id").HasColumnType("uuid");
        builder.Property(entity => entity.PayloadVersion).HasColumnName("payload_version").HasColumnType("integer").IsRequired();
        builder.Property(entity => entity.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(entity => entity.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.ReceivedAt).HasColumnName("received_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.RetryCount).HasColumnName("retry_count").HasColumnType("integer").IsRequired().HasDefaultValue(0);
        builder.Property(entity => entity.LastError).HasColumnName("last_error").HasColumnType("text");
        builder.HasIndex(entity => new { entity.Status, entity.ReceivedAt });
    }
}
