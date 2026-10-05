using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantExportPackageConfiguration
    : IEntityTypeConfiguration<TenantExportPackage>
{
    public void Configure(EntityTypeBuilder<TenantExportPackage> builder)
    {
        builder.ToTable("tenant_export_packages");
        builder.HasKey(item => item.ExportPackageId);
        builder.Property(item => item.ExportPackageId).HasColumnName("export_package_id").ValueGeneratedNever();
        builder.Property(item => item.TenantId).HasColumnName("tenant_id");
        builder.Property(item => item.RequestedByAccountId).HasColumnName("requested_by_account_id");
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.Property(item => item.ObjectKey).HasColumnName("object_key").HasMaxLength(500);
        builder.Property(item => item.ManifestChecksumSha256).HasColumnName("manifest_checksum_sha256").HasMaxLength(64);
        builder.Property(item => item.RecordCount).HasColumnName("record_count");
        builder.Property(item => item.GeneratedAt).HasColumnName("generated_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.HasOne(item => item.Tenant).WithMany().HasForeignKey(item => item.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.TenantId, item.Status, item.CreatedAt })
            .HasDatabaseName("ix_tenant_export_packages_tenant_status_created_at");
    }
}
