using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvent");
        builder.HasKey(x => x.AuditEventId);
        builder.Property(x => x.AuditEventId).HasColumnName("audit_event_id");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.Category).HasConversion<string>().HasColumnName("category").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Action).HasColumnName("action").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ActorType).HasConversion<string>().HasColumnName("actor_type").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ActorId).HasColumnName("actor_id");
        builder.Property(x => x.ResourceType).HasColumnName("resource_type").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ResourceId).HasColumnName("resource_id");
        builder.Property(x => x.Result).HasColumnName("result").HasMaxLength(200).IsRequired();
        builder.Property(x => x.IpAddress).HasColumnName("ip_address").HasMaxLength(200);
        builder.Property(x => x.CorrelationId).HasColumnName("correlation_id");
        builder.Property(x => x.OccurredAt).HasColumnName("occurred_at");
        builder.Property(x => x.IngestedAt).HasColumnName("ingested_at");
        builder.HasIndex(x => new { x.TenantId, x.OccurredAt });
        builder.HasIndex(x => new { x.Category, x.OccurredAt });
        builder.HasIndex(x => x.CorrelationId);
        builder.HasIndex(x => new { x.ResourceType, x.ResourceId, x.OccurredAt });
        // The Super Admin searches every association newest first; read backwards this index already has that order.
        builder.HasIndex(x => new { x.OccurredAt, x.AuditEventId });
        builder.ToTable("AuditEvent", t => {
            t.HasCheckConstraint("ck_audit_category", "category IN ('SECURITY','BUSINESS','ADMIN','PAYMENT','PRIVILEGED_ACCESS')");
            t.HasCheckConstraint("ck_audit_actor", "actor_type IN ('ACCOUNT','SYSTEM','PROVIDER')");
            t.HasCheckConstraint("ck_audit_result", "result IN ('SUCCESS','FAILURE','DENIED')");
            t.HasCheckConstraint("ck_audit_action", "btrim(action) <> '' AND btrim(resource_type) <> ''");
        });
    }
}
