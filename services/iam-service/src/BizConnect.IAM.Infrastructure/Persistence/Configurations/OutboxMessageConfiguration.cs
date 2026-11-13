using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_message", table =>
        {
            table.HasCheckConstraint("ck_outbox_message_structure_1", "payload_version >= 1");
        });
        builder.HasKey(x => x.EventId).HasName("pk_outbox_message");
        builder.Property(x => x.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.EventType).HasColumnName("event_type").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasColumnType("character varying(100)").HasMaxLength(100);
        builder.Property(x => x.AggregateId).HasColumnName("aggregate_id").HasColumnType("uuid");
        builder.Property(x => x.PayloadVersion).HasColumnName("payload_version").HasColumnType("integer").IsRequired();
        builder.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone").IsRequired();
        // The SA account status history reads one account's events, newest first.
        builder.HasIndex(x => new { x.AggregateId, x.OccurredAt }).HasDatabaseName("ix_outbox_message_aggregate_occurred_at");
    }
}
