using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessage", table =>
        {
            table.HasCheckConstraint("CK_OutboxMessage_status", "\"status\" IN ('PENDING', 'PUBLISHED', 'FAILED')");
        });
        builder.HasKey(entity => entity.EventId);
        builder.Property(entity => entity.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.EventType).HasColumnName("event_type").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(entity => entity.AggregateType).HasColumnName("aggregate_type").HasColumnType("varchar(100)").HasMaxLength(100);
        builder.Property(entity => entity.AggregateId).HasColumnName("aggregate_id").HasColumnType("uuid");
        builder.Property(entity => entity.PayloadVersion).HasColumnName("payload_version").HasColumnType("integer").IsRequired();
        builder.Property(entity => entity.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(entity => entity.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.PublishedAt).HasColumnName("published_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.RetryCount).HasColumnName("retry_count").HasColumnType("integer").IsRequired();
        builder.Property(entity => entity.LastError).HasColumnName("last_error").HasColumnType("text");
        builder.Property(entity => entity.NextAttemptAt).HasColumnName("next_attempt_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.ClaimToken).HasColumnName("claim_token").HasColumnType("uuid");
        builder.Property(entity => entity.LeaseUntil).HasColumnName("lease_until").HasColumnType("timestamptz");
        builder.HasIndex(entity => new { entity.Status, entity.OccurredAt });
    }
}
