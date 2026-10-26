using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class SupportRequestConfiguration : IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> builder)
    {
        builder.ToTable("support_requests", table =>
        {
            table.HasCheckConstraint("ck_support_requests_requester",
                "((tenant_id IS NULL) <> (requester_company_id IS NULL)) AND (recipient_tenant_id IS NULL OR requester_company_id IS NOT NULL)");
            table.HasCheckConstraint("ck_support_requests_status", "status IN ('OPEN','IN_PROGRESS','RESOLVED')");
        });
        builder.HasKey(item => item.SupportRequestId);
        builder.Property(item => item.SupportRequestId).HasColumnName("support_request_id").ValueGeneratedNever();
        builder.Property(item => item.TenantId).HasColumnName("tenant_id");
        builder.Property(item => item.RequesterCompanyId).HasColumnName("requester_company_id");
        builder.Property(item => item.RecipientTenantId).HasColumnName("recipient_tenant_id");
        builder.HasOne(item => item.RecipientTenant).WithMany().HasForeignKey(item => item.RecipientTenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.RecipientTenantId, item.CreatedAt });
        builder.Property(item => item.RequesterAccountId).HasColumnName("requester_account_id");
        builder.Property(item => item.Subject).HasColumnName("subject").HasMaxLength(200).IsRequired();
        builder.Property(item => item.Description).HasColumnName("description").IsRequired();
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.ResolvedAt).HasColumnName("resolved_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.ResolutionText).HasColumnName("resolution_text").HasMaxLength(8000);
        builder.Property(item => item.Version).HasColumnName("version").HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne(item => item.Tenant).WithMany().HasForeignKey(item => item.TenantId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.RequesterCompanyId, item.CreatedAt }).HasDatabaseName("ix_support_requests_company_created_at");
        builder.HasIndex(item => new { item.TenantId, item.Status, item.CreatedAt })
            .HasDatabaseName("ix_support_requests_tenant_status_created_at");
        builder.HasIndex(item => new { item.Status, item.CreatedAt })
            .HasDatabaseName("ix_support_requests_status_created_at");
    }
}
