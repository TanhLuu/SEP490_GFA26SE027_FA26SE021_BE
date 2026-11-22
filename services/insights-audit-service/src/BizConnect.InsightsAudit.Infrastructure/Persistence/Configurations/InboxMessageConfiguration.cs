using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("InboxMessage");
        builder.HasKey(x => x.EventId);
        builder.Property(x => x.EventId).HasColumnName("event_id");
        builder.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ProducerService).HasColumnName("producer_service").HasMaxLength(200).IsRequired();
        builder.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasMaxLength(200);
        builder.Property(x => x.AggregateId).HasColumnName("aggregate_id");
        builder.Property(x => x.PayloadVersion).HasColumnName("payload_version");
        builder.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.OccurredAt).HasColumnName("occurred_at");
        builder.Property(x => x.ReceivedAt).HasColumnName("received_at");
        builder.Property(x => x.ProcessedAt).HasColumnName("processed_at");
        builder.Property(x => x.Status).HasConversion<string>().HasColumnName("status").HasMaxLength(200).IsRequired();
        builder.HasIndex(x => new { x.ProducerService, x.OccurredAt });
        builder.ToTable("InboxMessage", t => {t.HasCheckConstraint("ck_inbox_status", "status IN ('PROCESSED')");t.HasCheckConstraint("ck_inbox_payload_version", "payload_version >= 1");});
    }
}
