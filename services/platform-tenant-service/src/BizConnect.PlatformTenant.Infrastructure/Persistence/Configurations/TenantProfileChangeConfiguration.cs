using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantProfileChangeConfiguration : IEntityTypeConfiguration<TenantProfileChange>
{
    public const string ValuePurpose = "platform.tenant.profile_change";
    public void Configure(EntityTypeBuilder<TenantProfileChange> b)
    {
        b.ToTable("tenant_profile_changes", t => t.HasCheckConstraint("ck_tenant_profile_change_source", "source IN ('TENANT_EDIT', 'REQUEST_APPROVED')"));
        b.HasKey(x => x.ChangeId);
        b.Property(x => x.ChangeId).HasColumnName("change_id").ValueGeneratedNever();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Field).HasColumnName("field").HasMaxLength(40).IsRequired();
        b.Property(x => x.OldValue).HasColumnName("old_value").IsPersonalData(ValuePurpose);
        b.Property(x => x.NewValue).HasColumnName("new_value").IsPersonalData(ValuePurpose);
        b.Property(x => x.Source).HasColumnName("source").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.RequestId).HasColumnName("request_id");
        b.Property(x => x.ChangedByAccountId).HasColumnName("changed_by_account_id");
        b.Property(x => x.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamp with time zone");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.ChangedAt });
    }
}
