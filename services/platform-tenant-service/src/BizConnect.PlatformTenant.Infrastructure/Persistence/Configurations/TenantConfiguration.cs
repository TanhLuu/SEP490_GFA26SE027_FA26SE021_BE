using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;
public sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public const string TaxIdPurpose = "platform.tenant.tax_id", TaxIdIndex = "TaxIdIndex";

    /// <summary>The blind index value to compare with, for a normalized tax ID.</summary>
    public static string Index(string normalizedTaxId) => PersonalData.Index(TaxIdPurpose, normalizedTaxId);

    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("tenants");
        builder.HasKey(tenant => tenant.TenantId);
        builder.Property(tenant => tenant.TenantId).HasColumnName("tenant_id").ValueGeneratedNever();
        builder.Property(tenant => tenant.TenantCode).HasColumnName("tenant_code").HasMaxLength(50).IsRequired();
        builder.Property(tenant => tenant.LegalName).HasColumnName("legal_name").HasMaxLength(255).IsRequired();
        builder.Property(tenant => tenant.TaxId).HasColumnName("tax_id").HasColumnType("varchar(256)").HasMaxLength(256).IsPersonalData(TaxIdPurpose);
        builder.HasBlindIndex(nameof(Tenant.TaxId), TaxIdIndex, "tax_id_index", TaxIdPurpose);
        builder.HasIndex(TaxIdIndex).IsUnique().HasFilter("tax_id_index IS NOT NULL").HasDatabaseName("ux_tenants_tax_id_index");
        builder.Property(tenant => tenant.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(tenant => tenant.ProvisionedAt).HasColumnName("provisioned_at").HasColumnType("timestamp with time zone");
        builder.Property(tenant => tenant.ActivatedAt).HasColumnName("activated_at").HasColumnType("timestamp with time zone");
        builder.Property(tenant => tenant.ClosedAt).HasColumnName("closed_at").HasColumnType("timestamp with time zone");
        builder.Property(tenant => tenant.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(tenant => tenant.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(tenant => tenant.Version).HasColumnName("version").IsConcurrencyToken().IsRequired();
        builder.HasIndex(tenant => tenant.TenantCode).IsUnique().HasDatabaseName("ux_tenants_tenant_code");
        builder.HasIndex(tenant => tenant.Status).HasDatabaseName("ix_tenants_status");
        builder.Property(tenant => tenant.Subdomain).HasColumnName("subdomain").HasMaxLength(63);
        builder.HasIndex(tenant => tenant.Subdomain).IsUnique().HasFilter("subdomain IS NOT NULL").HasDatabaseName("ux_tenants_subdomain");
        builder.ToTable(table => table.HasCheckConstraint("ck_tenants_subdomain", "subdomain IS NULL OR subdomain ~ '^[a-z0-9](?:[a-z0-9-]{1,61}[a-z0-9])?$'"));
    }
}
