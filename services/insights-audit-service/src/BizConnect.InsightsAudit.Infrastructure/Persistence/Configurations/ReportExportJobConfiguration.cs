using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class ReportExportJobConfiguration : IEntityTypeConfiguration<ReportExportJob>
{
    public void Configure(EntityTypeBuilder<ReportExportJob> builder)
    {
        builder.ToTable("ReportExportJob");
        builder.HasKey(x => x.ReportExportJobId);
        builder.Property(x => x.ReportExportJobId).HasColumnName("report_export_job_id");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.RequestedByAccountId).HasColumnName("requested_by_account_id");
        builder.Property(x => x.ReportCode).HasColumnName("report_code").HasMaxLength(200).IsRequired();
        builder.Property(x => x.FilterJson).HasColumnName("filter_json").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Format).HasColumnName("format").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasColumnName("status").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(512);
        builder.Property(x => x.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(200);
        builder.Property(x => x.RequestedAt).HasColumnName("requested_at");
        builder.Property(x => x.CompletedAt).HasColumnName("completed_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.HasIndex(x => new { x.TenantId, x.RequestedByAccountId, x.RequestedAt });
        builder.HasIndex(x => x.Status);
        builder.ToTable("ReportExportJob", t => {
            t.HasCheckConstraint("ck_report_format", "format IN ('CSV','XLSX','PDF')");
            t.HasCheckConstraint("ck_report_status", "status IN ('QUEUED','PROCESSING','READY','FAILED','EXPIRED')");
            t.HasCheckConstraint("ck_report_ready", "status <> 'READY' OR (object_key IS NOT NULL AND checksum_sha256 IS NOT NULL AND checksum_sha256 ~ '^[0-9a-f]{64}$' AND completed_at IS NOT NULL AND expires_at IS NOT NULL AND expires_at > completed_at)");
        });
    }
}
