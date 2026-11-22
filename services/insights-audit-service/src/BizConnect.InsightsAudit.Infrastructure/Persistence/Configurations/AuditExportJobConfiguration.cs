using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class AuditExportJobConfiguration : IEntityTypeConfiguration<AuditExportJob>
{
    public void Configure(EntityTypeBuilder<AuditExportJob> builder)
    {
        builder.ToTable("AuditExportJob");
        builder.HasKey(x => x.AuditExportJobId);
        builder.Property(x => x.AuditExportJobId).HasColumnName("audit_export_job_id");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.RequestedByAccountId).HasColumnName("requested_by_account_id");
        builder.Property(x => x.FilterJson).HasColumnName("filter_json").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasColumnName("status").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(512);
        builder.Property(x => x.RequestedAt).HasColumnName("requested_at");
        builder.Property(x => x.CompletedAt).HasColumnName("completed_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.HasIndex(x => new { x.TenantId, x.RequestedByAccountId, x.RequestedAt });
        builder.HasIndex(x => x.Status);
        builder.ToTable("AuditExportJob", t => {
            t.HasCheckConstraint("ck_audit_export_status", "status IN ('QUEUED','PROCESSING','READY','FAILED','EXPIRED')");
            t.HasCheckConstraint("ck_audit_export_ready", "status <> 'READY' OR (object_key IS NOT NULL AND completed_at IS NOT NULL AND expires_at IS NOT NULL AND expires_at > completed_at)");
        });
    }
}
